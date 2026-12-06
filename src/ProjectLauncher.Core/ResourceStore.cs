using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum ResourceKind
{
    Icon = 1, Logo, Card, Background, Screenshot, Music, FrontCover, BackCover, Spine,
    Interior, FullCover, Disc, Manual, Booklet
}

public sealed record GameResource(ResourceKind Kind, int Slot, string Name, long Bytes, bool Present);
public sealed record ResourceUsage(long Bytes, int UniqueFiles, int MissingFiles);
public sealed record ResourceCleanup(int Files, long Bytes);
public sealed record PresentationImage(string Extension, byte[] Bytes);

public sealed class ResourceStore
{
    private readonly LauncherDatabase _database;
    private readonly string _mediaRoot;
    private readonly string _objects;

    internal ResourceStore(LauncherDatabase database)
    {
        _database = database;
        _mediaRoot = Path.Combine(Path.GetDirectoryName(database.FilePath)!, "media");
        _objects = Path.Combine(_mediaRoot, "objects");
    }

    public void Import(long gameId, ResourceKind kind, string source)
    {
        if (!Path.IsPathFullyQualified(source) || !AcceptsFileName(kind, Path.GetFileName(source)))
            throw new ArgumentException("Unsupported resource file.", nameof(source));

        using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using (var connection = _database.Open())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            LinkFile(connection, transaction, gameId, kind, Path.GetFileName(source), input);
            transaction.Commit();
        }

        PruneAfterWrite();
    }

    internal void LinkFile(SqliteConnection connection, SqliteTransaction transaction, long gameId, ResourceKind kind,
        string name, FileStream input, bool replaceOccupied = true)
    {
        if (input.Length == 0)
            throw new InvalidDataException("Empty resource.");
        bool multiple = kind is ResourceKind.Screenshot or ResourceKind.Disc;
        if (!multiple && !replaceOccupied)
        {
            using var existing = new SqliteCommand("""
                SELECT o.hash, o.bytes FROM game_media m JOIN media_objects o ON o.hash=m.hash
                WHERE m.game_id=$game AND m.kind=$kind;
                """, connection, transaction);
            existing.Parameters.AddWithValue("$game", gameId);
            existing.Parameters.AddWithValue("$kind", (int)kind);
            using var reader = existing.ExecuteReader();
            if (reader.Read() && Present(reader.GetString(0), reader.GetInt64(1)))
                return;
        }
        string hash = Convert.ToHexString(SHA256.HashData(input));
        EnsureObjectDirectory();
        using var add = new SqliteCommand("INSERT INTO media_objects VALUES($hash, $bytes) ON CONFLICT(hash) DO NOTHING;", connection, transaction);
        add.Parameters.AddWithValue("$hash", hash);
        add.Parameters.AddWithValue("$bytes", input.Length);
        add.ExecuteNonQuery();

        string sql = multiple ? """
            INSERT INTO game_media (game_id, kind, slot, hash, original_name)
            SELECT $game, $kind, coalesce(max(slot), -1)+1, $hash, $name FROM game_media
            WHERE game_id=$game AND kind=$kind
            ON CONFLICT(game_id, kind, hash) DO NOTHING;
            """ : """
            INSERT INTO game_media VALUES($game, $kind, 0, $hash, $name)
            ON CONFLICT(game_id, kind, slot) DO UPDATE SET hash=excluded.hash, original_name=excluded.original_name;
            """;
        using var link = new SqliteCommand(sql, connection, transaction);
        link.Parameters.AddWithValue("$game", gameId);
        link.Parameters.AddWithValue("$kind", (int)kind);
        link.Parameters.AddWithValue("$hash", hash);
        link.Parameters.AddWithValue("$name", name);
        link.ExecuteNonQuery();

        WriteObject(hash, input);
    }

    public IReadOnlyList<GameResource> List(long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT m.kind, m.slot, m.original_name, o.bytes, o.hash FROM game_media m
            JOIN media_objects o ON o.hash=m.hash WHERE m.game_id=$game ORDER BY m.kind, m.slot;
            """, connection);
        command.Parameters.AddWithValue("$game", gameId);
        using var reader = command.ExecuteReader();
        var items = new List<GameResource>();
        while (reader.Read())
        {
            long bytes = reader.GetInt64(3);
            items.Add(new GameResource((ResourceKind)reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2), bytes,
                Present(reader.GetString(4), bytes)));
        }
        return items;
    }

    public PresentationImage? ReadPresentationImage(long gameId, ResourceKind kind)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT m.original_name, o.bytes, o.hash FROM game_media m
            JOIN media_objects o ON o.hash=m.hash WHERE m.game_id=$game AND m.kind=$kind AND m.slot=0;
            """, connection);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$kind", (int)kind);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return null;
        string extension = Path.GetExtension(reader.GetString(0)).ToLowerInvariant();
        if (extension is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp"))
            return null;
        long bytes = reader.GetInt64(1);
        string hash = reader.GetString(2);
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);
        if (bytes is <= 0 or > 16 * 1024 * 1024 || !Present(hash, bytes))
            return null;
        using var file = File.Open(Path.Combine(_objects, hash), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        var data = new byte[(int)bytes];
        file.ReadExactly(data);
        return new PresentationImage(extension, data);
    }

    public ResourceUsage Usage(LauncherInterface interfaces = LauncherInterface.All, long? gameId = null, string? platform = null,
        ResourceKind? kind = null, ResourcePreferences? preferences = null)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT o.hash, o.bytes, m.kind FROM game_media m JOIN media_objects o ON o.hash=m.hash
            JOIN games g ON m.game_id=g.id WHERE ($game IS NULL OR m.game_id=$game)
                AND ($platform IS NULL OR g.platform_key=$platform)
                AND ($kind IS NULL OR m.kind=$kind);
            """, connection);
        command.Parameters.AddWithValue("$game", (object?)gameId ?? DBNull.Value);
        command.Parameters.AddWithValue("$platform", platform is null ? DBNull.Value : platform.Trim().Normalize().ToUpperInvariant());
        command.Parameters.AddWithValue("$kind", kind is null ? DBNull.Value : (int)kind.Value);
        using var reader = command.ExecuteReader();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int missing = 0;
        long total = 0;
        while (reader.Read())
        {
            string hash = reader.GetString(0);
            long bytes = reader.GetInt64(1);
            if (!(preferences ?? ResourcePreferences.Default).Allows(interfaces, (ResourceKind)reader.GetInt32(2)) || !seen.Add(hash))
                continue;
            if (Present(hash, bytes))
                total += bytes;
            else
                missing++;
        }
        return new ResourceUsage(total, seen.Count - missing, missing);
    }

    public void Remove(long gameId, ResourceKind kind, int slot)
    {
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("DELETE FROM game_media WHERE game_id=$game AND kind=$kind AND slot=$slot;", connection))
        {
            command.Parameters.AddWithValue("$game", gameId);
            command.Parameters.AddWithValue("$kind", (int)kind);
            command.Parameters.AddWithValue("$slot", slot);
            command.ExecuteNonQuery();
        }
        PruneAfterWrite();
    }

    public ResourceCleanup Prune()
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);

        var referenced = new HashSet<string>(StringComparer.Ordinal);
        using (var query = new SqliteCommand("SELECT DISTINCT hash FROM game_media;", connection, transaction))
        using (var reader = query.ExecuteReader())
        {
            while (reader.Read())
                referenced.Add(reader.GetString(0));
        }

        int count = 0;
        long bytes = 0;
        if (Directory.Exists(_objects))
        {
            foreach (var file in new DirectoryInfo(_objects).EnumerateFiles())
            {
                bool objectFile = IsHash(file.Name) && !referenced.Contains(file.Name.ToUpperInvariant());
                bool stageFile = file.Name.EndsWith(".stage", StringComparison.Ordinal) && Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name), "N", out _);
                if ((!objectFile && !stageFile) || file.Attributes.HasFlag(FileAttributes.ReparsePoint))
                    continue;
                long length = file.Length;
                file.Delete();
                count++;
                bytes += length;
            }
        }

        using var clean = new SqliteCommand("DELETE FROM media_objects WHERE NOT EXISTS (SELECT 1 FROM game_media WHERE game_media.hash=media_objects.hash);", connection, transaction);
        clean.ExecuteNonQuery();
        transaction.Commit();
        return new ResourceCleanup(count, bytes);
    }

    internal void PruneAfterWrite()
    {
        try { Prune(); }
        catch (IOException) { /* The next maintenance pass can retry. */ }
        catch (UnauthorizedAccessException) { /* References are already committed. */ }
        catch (SqliteException) { /* A concurrent writer can delay cleanup. */ }
    }

    private void WriteObject(string hash, FileStream input)
    {
        string final = Path.Combine(_objects, hash);
        if (File.Exists(final))
        {
            var attributes = File.GetAttributes(final);
            if (attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Unexpected link in the resource folder.");
            using var existing = File.OpenRead(final);
            if (existing.Length == input.Length && Convert.ToHexString(SHA256.HashData(existing)) == hash)
                return;
        }

        string driveRoot = Path.GetPathRoot(_objects)!;
        if (!driveRoot.StartsWith(@"\\", StringComparison.Ordinal)
            && new DriveInfo(driveRoot).AvailableFreeSpace < input.Length)
            throw new IOException("Insufficient free space.");

        string staged = Path.Combine(_objects, Guid.NewGuid().ToString("N") + ".stage");
        try
        {
            input.Position = 0;
            using (var output = File.Open(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                input.CopyTo(output);
                output.Flush(flushToDisk: true);
            }
            File.Move(staged, final, overwrite: true);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    private bool Present(string hash, long bytes)
    {
        if (!IsHash(hash))
            return false;
        var file = new FileInfo(Path.Combine(_objects, hash));
        return file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint) && file.Length == bytes;
    }

    private void EnsureObjectDirectory()
    {
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);
        Directory.CreateDirectory(_objects);
    }

    private static void VerifyDirectory(string path)
    {
        if (Directory.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Unexpected link in the resource folder.");
    }

    private static bool IsHash(string name) => name.Length == 64 && name.All(Uri.IsHexDigit);

    internal static bool AcceptsFileName(ResourceKind kind, string name)
    {
        if (!Enum.IsDefined(kind) || name.Length is < 1 or > 255 || name != Path.GetFileName(name)
            || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return false;
        string extension = Path.GetExtension(name);
        extension = extension.ToLowerInvariant();
        bool image = extension is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" or ".gif";
        return kind switch
        {
            ResourceKind.Manual => image || extension is ".pdf" or ".cbz",
            ResourceKind.Music => extension is ".flac" or ".wav" or ".mp3" or ".ogg" or ".m4a" or ".aac",
            _ => image
        };
    }

    public static bool Uses(LauncherInterface interfaces, ResourceKind kind) => kind switch
    {
        ResourceKind.Icon => interfaces.HasFlag(LauncherInterface.Grid),
        ResourceKind.Card => interfaces.HasFlag(LauncherInterface.Xmb),
        ResourceKind.Background => (interfaces & (LauncherInterface.Grid | LauncherInterface.Xmb)) != 0,
        _ => interfaces != 0
    };
}
