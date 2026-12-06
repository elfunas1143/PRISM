using System.Globalization;
using System.Text;
using ValveKeyValue;

namespace ProjectLauncher.Core;

public sealed record SteamInstallation(uint AppId, string Title, string Folder);
public sealed record SteamScan(string ClientFolder, IReadOnlyList<SteamInstallation> Games, int OtherApps, int Unclassified, bool Complete);

public static class SteamScanner
{
    private const uint AppInfo39 = 0x07564427;
    private const uint AppInfo40 = 0x07564428;
    private const uint AppInfo41 = 0x07564429;
    private const uint AppInfo42 = 0x0756442A;

    public static SteamScan Scan(string clientFolder)
    {
        if (!IsLocalPath(clientFolder))
            throw new ArgumentException("An absolute Steam path is required.", nameof(clientFolder));
        string root = Path.GetFullPath(clientFolder);
        string mainApps = Path.Combine(root, "steamapps");
        if (!Directory.Exists(mainApps))
            throw new DirectoryNotFoundException("Steam's steamapps folder was not found.");

        var libraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { mainApps };
        string libraryFile = Path.Combine(mainApps, "libraryfolders.vdf");
        bool complete = true;
        try
        {
            KVDocument entries = ReadText(libraryFile);
            if (!entries.Root.IsCollection || !string.Equals(entries.Name, "libraryfolders", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Unexpected Steam library document.");
            foreach (var (index, library) in entries.Root.Children)
            {
                if (!uint.TryParse(index, CultureInfo.InvariantCulture, out _))
                    continue;
                string? path = library.IsCollection ? ReadValue(library, "path") : Scalar(library);
                if (path is null || !IsLocalPath(path))
                {
                    complete = false;
                    continue;
                }
                libraries.Add(Path.Combine(Path.GetFullPath(path), "steamapps"));
            }
        }
        catch (Exception error) when (IsReadFailure(error)) { complete = false; }

        var manifests = new Dictionary<uint, SteamInstallation>();
        foreach (string steamapps in libraries)
        {
            try
            {
                foreach (string file in Directory.EnumerateFiles(steamapps, "appmanifest_*.acf"))
                {
                    try
                    {
                        if (ReadManifest(steamapps, file) is { } installation)
                            manifests.TryAdd(installation.AppId, installation);
                    }
                    catch (Exception error) when (IsReadFailure(error)) { complete = false; }
                }
            }
            catch (Exception error) when (IsReadFailure(error)) { complete = false; }
        }

        var classified = new Dictionary<uint, bool>();
        if (manifests.Count > 0)
        {
            try { classified = ReadTypes(Path.Combine(root, "appcache"), manifests.Keys); }
            catch (Exception error) when (IsReadFailure(error)) { complete = false; }
        }
        int unclassified = manifests.Count - classified.Count;
        var games = manifests.Values.Where(entry => classified.GetValueOrDefault(entry.AppId))
            .OrderBy(entry => entry.Title, StringComparer.OrdinalIgnoreCase).ThenBy(entry => entry.AppId).ToArray();
        return new(root, games, classified.Count - games.Length, unclassified, complete && unclassified == 0);
    }

    private static SteamInstallation? ReadManifest(string steamapps, string file)
    {
        KVDocument document = ReadText(file);
        if (!document.Root.IsCollection || !string.Equals(document.Name, "AppState", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Unexpected Steam manifest.");
        string fileName = Path.GetFileNameWithoutExtension(file);
        if (!uint.TryParse(fileName["appmanifest_".Length..], CultureInfo.InvariantCulture, out uint fromFile)
            || !uint.TryParse(ReadValue(document.Root, "appid"), CultureInfo.InvariantCulture, out uint app)
            || app == 0 || app != fromFile
            || !uint.TryParse(ReadValue(document.Root, "StateFlags"), CultureInfo.InvariantCulture, out uint flags))
            throw new InvalidDataException("Invalid Steam manifest identity or state.");
        if ((flags & 4) == 0 || (flags & 1) != 0)
            return null;

        string? title = ReadValue(document.Root, "name")?.Trim();
        string? folder = ReadValue(document.Root, "installdir");
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(folder) || folder is "." or ".."
            || folder.Contains('/') || folder.Contains('\\') || folder.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0
            || folder.EndsWith(' ') || folder.EndsWith('.'))
            throw new InvalidDataException("Invalid Steam title or installation directory.");
        string path = Path.Combine(steamapps, "common", folder);
        return Directory.Exists(path) ? new SteamInstallation(app, title, path) : null;
    }

    private static Dictionary<uint, bool> ReadTypes(string cache, IEnumerable<uint> ids)
    {
        string shards = Path.Combine(cache, "appinfo");
        string monolithic = Path.Combine(cache, "appinfo.vdf");
        var result = new Dictionary<uint, bool>();
        if (Directory.Exists(shards))
        {
            foreach (var shard in ids.GroupBy(ShardIndex))
            {
                string file = Path.Combine(shards, $"appinfo_{shard.Key:x2}.vdf");
                try { ReadShard(file, shard.Key, shard.ToHashSet(), result); }
                catch (Exception error) when (IsReadFailure(error)) { }
            }
        }
        var missing = ids.Where(id => !result.ContainsKey(id)).ToArray();
        if (missing.Length > 0 && File.Exists(monolithic))
        {
            try
            {
                foreach (var (id, game) in ReadMonolithicTypes(monolithic, missing))
                    result.Add(id, game);
            }
            catch (Exception error) when (result.Count > 0 && IsReadFailure(error)) { }
        }
        return result;
    }

    private static uint ShardIndex(uint id)
    {
        id = unchecked((id ^ (id >> 16)) * 0x85EBCA6B);
        id = unchecked((id ^ (id >> 13)) * 0xC2B2AE35);
        return (id ^ (id >> 16)) & 0xFF;
    }

    private static void ReadShard(string file, uint shard, HashSet<uint> remaining, Dictionary<uint, bool> result)
    {
        const int headerSize = 44;
        const int indexPrefix = 16;
        const int typeOffset = 37;
        using var stream = Open(file);
        using var binary = new BinaryReader(stream);
        if (binary.ReadUInt32() != AppInfo42 || binary.ReadUInt32() != 1 || binary.ReadUInt32() != shard
            || binary.ReadUInt32() != 256)
            throw new InvalidDataException("Unexpected Steam cache shard.");
        uint count = binary.ReadUInt32();
        uint indexSize = binary.ReadUInt32();
        long limit = headerSize + (long)indexSize;
        if (limit > stream.Length || count > indexSize / indexPrefix)
            throw new InvalidDataException("Invalid Steam cache index.");
        stream.Position = headerSize;
        var read = new Dictionary<uint, bool>();
        for (int index = 0; index < count && remaining.Count > 0; index++)
        {
            if (stream.Position + indexPrefix > limit)
                throw new InvalidDataException("Truncated Steam cache index.");
            uint id = binary.ReadUInt32();
            stream.Position += 8; // Offset and size of the binary record.
            uint length = binary.ReadUInt32();
            long end = stream.Position + length;
            if (length < typeOffset + sizeof(uint) || end > limit || ShardIndex(id) != shard)
                throw new InvalidDataException("Invalid Steam cache entry.");
            if (remaining.Remove(id))
            {
                stream.Position += typeOffset;
                uint type = binary.ReadUInt32();
                if (type != 0)
                    read.Add(id, type == 1);
            }
            stream.Position = end;
        }
        foreach (var (id, game) in read)
            result.Add(id, game);
    }

    private static Dictionary<uint, bool> ReadMonolithicTypes(string path, IEnumerable<uint> ids)
    {
        using var stream = Open(path);
        using var binary = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
        uint version = binary.ReadUInt32();
        if (version is not (AppInfo39 or AppInfo40 or AppInfo41))
            throw new InvalidDataException("Unsupported Steam appinfo version.");
        binary.ReadUInt32(); // Steam universe.
        var options = new KVSerializerOptions();
        long limit = stream.Length;
        if (version == AppInfo41)
        {
            limit = binary.ReadInt64();
            long start = stream.Position;
            if (limit <= start || limit > stream.Length - sizeof(uint))
                throw new InvalidDataException("Invalid Steam string table offset.");
            stream.Position = limit;
            uint count = binary.ReadUInt32();
            if (count > 250_000 || count > stream.Length - stream.Position)
                throw new InvalidDataException("Invalid Steam string table size.");
            var strings = new List<string>((int)count);
            for (int index = 0; index < count; index++)
                strings.Add(ReadString(binary));
            options.StringTable = new StringTable(strings);
            stream.Position = start;
        }

        var serializer = KVSerializer.Create(KVSerializationFormat.KeyValues1Binary);
        var remaining = ids.ToHashSet();
        var result = new Dictionary<uint, bool>();
        int headerBytes = version == AppInfo39 ? 40 : 60;
        while (remaining.Count > 0 && stream.Position <= limit - sizeof(uint))
        {
            uint id = binary.ReadUInt32();
            if (id == 0)
                break;
            uint size = binary.ReadUInt32();
            long end = stream.Position + size;
            if (size < headerBytes || end > limit)
                throw new InvalidDataException("Invalid Steam appinfo record size.");
            if (remaining.Remove(id) && size - headerBytes <= 8 * 1024 * 1024)
            {
                stream.Position += headerBytes;
                byte[] content = binary.ReadBytes((int)size - headerBytes);
                try
                {
                    using var entry = new MemoryStream(content, writable: false);
                    var document = serializer.Deserialize(entry, options);
                    var common = Child(document.Root, "common");
                    if (common is not null && ReadValue(common, "type") is { Length: > 0 } type)
                        result.Add(id, type.Equals("game", StringComparison.OrdinalIgnoreCase));
                }
                catch (Exception error) when (IsReadFailure(error)) { }
            }
            stream.Position = end;
        }
        return result;
    }

    private static string ReadString(BinaryReader input)
    {
        Span<byte> bytes = stackalloc byte[4096];
        for (int size = 0; size < bytes.Length; size++)
        {
            byte value = input.ReadByte();
            if (value == 0)
                return Encoding.UTF8.GetString(bytes[..size]);
            bytes[size] = value;
        }
        throw new InvalidDataException("Steam cache string is too long.");
    }

    private static KVDocument ReadText(string path)
    {
        using var stream = Open(path);
        if (stream.Length > 2 * 1024 * 1024)
            throw new InvalidDataException("Steam document is too large.");
        return KVSerializer.Create(KVSerializationFormat.KeyValues1Text).Deserialize(stream);
    }

    private static FileStream Open(string file) => File.Open(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    internal static bool IsLocalPath(string path) => Path.IsPathFullyQualified(path)
        && !path.StartsWith("\\\\", StringComparison.Ordinal) && !path.StartsWith("//", StringComparison.Ordinal);

    private static KVObject? Child(KVObject root, string key) => root.IsCollection
        ? root.Children.FirstOrDefault(item => item.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value : null;

    private static string? ReadValue(KVObject root, string key) => Child(root, key) is { } value ? Scalar(value) : null;
    private static string? Scalar(KVObject value) => value.IsNull || value.IsCollection || value.IsArray ? null : value.ToString();

    private static bool IsReadFailure(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException
        or InvalidOperationException or FormatException or OverflowException or KeyValueException;
}
