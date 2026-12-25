using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum ResourceKind
{
    Icon = 1, Logo, Card, Background, Screenshot, Music, FrontCover, BackCover, Spine,
    Interior, FullCover, Disc, Manual, Booklet
}

public sealed record GameResource(ResourceKind Kind, int Slot, string Name, long Bytes, bool Present)
{
    public bool Edited { get; init; }
    public bool CanEdit { get; init; }
    public string? CommonsPage { get; init; }
}
/// <summary>R14: stored bytes of one resource type.</summary>
public sealed record ResourceKindUsage(ResourceKind Kind, long Bytes, int Files);

/// <summary>R14: one large stored file; <paramref name="Games"/> counts the games that share it.</summary>
public sealed record LargeResource(long GameId, string Game, string Platform, ResourceKind Kind, long Bytes, int Games);

public sealed record ResourceUsage(long Bytes, int UniqueFiles, int MissingFiles)
{
    public long CompressionSavings { get; init; }
}
public sealed record ResourceCleanup(int Files, long Bytes);
public sealed record PresentationImage(string Extension, byte[] Bytes);
public sealed record ResourceEditSource(PresentationImage Image, string OriginalHash, string? EditedHash);
public sealed record PresentationSource(string Hash, long Size, string Extension);

/// <summary>Where a resource came from (R7): the provider, the image it was downloaded from and how it was described.</summary>
public sealed record ResourceOrigin(string Provider, string Image, string Label);

public sealed class ResourceStore
{
    private int _version;

    /// <summary>Grows whenever a game's artwork changes, so caches of decoded images can tell they are stale.</summary>
    public int Version => Volatile.Read(ref _version);

    public const int MaxPresentationImageBytes = 16 * 1024 * 1024;
    private readonly LauncherDatabase _database;
    private readonly string _mediaRoot;
    private readonly string _objects;

    internal ResourceStore(LauncherDatabase database)
    {
        _database = database;
        _mediaRoot = Path.Combine(Path.GetDirectoryName(database.FilePath)!, "media");
        _objects = Path.Combine(_mediaRoot, "objects");
    }

    public bool PreferPortableCompression
    {
        get
        {
            using var connection = _database.Open();
            return ReadPortablePreference(connection, null);
        }
        set
        {
            using var connection = _database.Open();
            using var command = new SqliteCommand("""
                INSERT INTO resource_storage_settings(id, prefer_portable) VALUES(1,$value)
                ON CONFLICT(id) DO UPDATE SET prefer_portable=excluded.prefer_portable;
                """, connection);
            command.Parameters.AddWithValue("$value", value);
            command.ExecuteNonQuery();
        }
    }

    private static bool ReadPortablePreference(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = new SqliteCommand("SELECT prefer_portable FROM resource_storage_settings WHERE id=1;", connection, transaction);
        return command.ExecuteScalar() is 1L;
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

    /// <summary>The most discs a game can keep a label for (R7): disc 1 is slot 0, disc 9 is slot 8.</summary>
    public const int MaxDiscs = 9;

    /// <summary>
    /// Stores a resource in a given slot, replacing what was there (R7): a disc label by its number, or the single
    /// resource of any other kind (slot 0). The image of one disc can be another's too: the same content is kept once.
    /// </summary>
    public void ImportAt(long gameId, ResourceKind kind, int slot, string name, Stream input, string? commonsPage = null,
        ResourceOrigin? origin = null)
    {
        if (!AcceptsFileName(kind, name))
            throw new ArgumentException("Unsupported resource file.", nameof(name));
        if (slot != 0 && !(kind == ResourceKind.Disc && slot is >= 0 and < MaxDiscs))
            throw new ArgumentOutOfRangeException(nameof(slot));
        if (input.Length == 0)
            throw new InvalidDataException("Empty resource.");
        using (var connection = _database.Open())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            string hash = StoreObject(connection, transaction, input);
            using var command = new SqliteCommand("""
                DELETE FROM game_media WHERE game_id=$game AND kind=$kind AND slot=$slot;
                SELECT slot FROM game_media WHERE game_id=$game AND kind=$kind AND hash=$hash;
                """, connection, transaction);
            BindSlot(command, gameId, kind, slot);
            command.Parameters.AddWithValue("$hash", hash);
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$commons", (object?)commonsPage ?? DBNull.Value);
            command.Parameters.AddWithValue("$provider", (object?)origin?.Provider ?? DBNull.Value);
            command.Parameters.AddWithValue("$image", (object?)origin?.Image ?? DBNull.Value);
            command.Parameters.AddWithValue("$label", (object?)origin?.Label ?? DBNull.Value);
            object? other = command.ExecuteScalar();
            // A game keeps each image once. A disc given disc 1's image simply shows disc 1's label (the fallback);
            // the same image given to another disc moves there.
            if (other is null)
                command.CommandText = """
                    INSERT INTO game_media(game_id, kind, slot, hash, original_name, commons_page, source_provider, source_image, source_label)
                    VALUES($game, $kind, $slot, $hash, $name, $commons, $provider, $image, $label);
                    """;
            else if (slot > 0 && other is 0L)
                command.CommandText = "";
            else
                command.CommandText = """
                    UPDATE game_media SET slot=$slot, source_provider=coalesce($provider, source_provider), source_image=coalesce($image, source_image),
                        source_label=coalesce($label, source_label) WHERE game_id=$game AND kind=$kind AND hash=$hash;
                    """;
            if (command.CommandText.Length > 0)
                command.ExecuteNonQuery();
            transaction.Commit();
        }
        Interlocked.Increment(ref _version);
        PruneAfterWrite();
    }

    /// <summary>Where the resource in a slot came from, when it was chosen in the resource manager.</summary>
    public ResourceOrigin? Origin(long gameId, ResourceKind kind, int slot = 0)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT source_provider, source_image, source_label FROM game_media
            WHERE game_id=$game AND kind=$kind AND slot=$slot AND source_provider IS NOT NULL;
            """, connection);
        BindSlot(command, gameId, kind, slot);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new ResourceOrigin(reader.GetString(0), reader.IsDBNull(1) ? "" : reader.GetString(1), reader.IsDBNull(2) ? "" : reader.GetString(2)) : null;
    }

    // The lock of a game («Lock this game», R7) was removed at the user's request (2026-12-12): its table,
    // game_artwork_locks, stays in the schema for older databases and backups, and is no longer read.

    /// <summary>A local file stored in a given slot (see <see cref="ImportAt(long, ResourceKind, int, string, Stream, string?)"/>).</summary>
    public void ImportAt(long gameId, ResourceKind kind, int slot, string source)
    {
        if (!Path.IsPathFullyQualified(source))
            throw new ArgumentException("Unsupported resource file.", nameof(source));
        using var input = File.Open(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        ImportAt(gameId, kind, slot, Path.GetFileName(source), input);
    }

    internal bool LinkFile(SqliteConnection connection, SqliteTransaction transaction, long gameId, ResourceKind kind,
        string name, Stream input, bool replaceOccupied = true, string? commonsPage = null)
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
                return false;
        }
        string hash = StoreObject(connection, transaction, input);

        string sql = multiple ? """
            INSERT INTO game_media (game_id, kind, slot, hash, original_name, commons_page)
            SELECT $game, $kind, coalesce(max(slot), -1)+1, $hash, $name, $commons FROM game_media
            WHERE game_id=$game AND kind=$kind
            ON CONFLICT(game_id, kind, hash) DO NOTHING;
            """ : """
            INSERT INTO game_media(game_id, kind, slot, hash, original_name, commons_page) VALUES($game, $kind, 0, $hash, $name, $commons)
            ON CONFLICT(game_id, kind, slot) DO UPDATE SET hash=excluded.hash, original_name=excluded.original_name,
                commons_page=CASE WHEN game_media.hash=excluded.hash THEN coalesce(excluded.commons_page, game_media.commons_page) ELSE excluded.commons_page END;
            """;
        using var link = new SqliteCommand(sql, connection, transaction);
        link.Parameters.AddWithValue("$game", gameId);
        link.Parameters.AddWithValue("$kind", (int)kind);
        link.Parameters.AddWithValue("$hash", hash);
        link.Parameters.AddWithValue("$name", name);
        link.Parameters.AddWithValue("$commons", (object?)commonsPage ?? DBNull.Value);
        bool linked = link.ExecuteNonQuery() != 0;
        Interlocked.Increment(ref _version);
        return linked;

    }

    public int ImportSteamArtwork(long gameId, uint appId, string clientFolder, IReadOnlyCollection<SteamArtworkCandidate> selection,
        ArtworkRegion preferred = ArtworkRegion.Any)
    {
        var available = SteamArtwork.Find(clientFolder, appId, preferred).ToHashSet();
        if (selection.Count == 0 || selection.Select(item => item.Kind).Distinct().Count() != selection.Count
            || selection.Any(item => !available.Contains(item)))
            throw new ArgumentException("The selected artwork no longer matches this Steam cache.", nameof(selection));
        int added = 0;
        using (var connection = _database.Open())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            using var game = new SqliteCommand("SELECT app_id FROM steam_installations WHERE game_id=$game;", connection, transaction);
            game.Parameters.AddWithValue("$game", gameId);
            if (!Equals(game.ExecuteScalar(), (long)appId))
                throw new InvalidOperationException("The game does not match the Steam app ID.");
            var occupied = new HashSet<ResourceKind>();
            using (var links = new SqliteCommand("SELECT kind FROM game_media WHERE game_id=$game;", connection, transaction))
            {
                links.Parameters.AddWithValue("$game", gameId);
                using var rows = links.ExecuteReader();
                while (rows.Read())
                    occupied.Add((ResourceKind)rows.GetInt32(0));
            }
            foreach (var item in selection)
            {
                if (occupied.Contains(item.Kind))
                    continue;
                using var stream = File.Open(item.Path, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (stream.Length > MaxPresentationImageBytes)
                    throw new InvalidDataException("Steam artwork exceeds the supported image size.");
                if (LinkFile(connection, transaction, gameId, item.Kind, Path.GetFileName(item.Path), stream))
                    added++;
            }
            transaction.Commit();
        }
        PruneAfterWrite();
        return added;
    }

    public IReadOnlyList<GameResource> List(long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT m.kind, m.slot, m.original_name, o.bytes, o.hash, e.hash, edited.bytes, m.commons_page FROM game_media m
            JOIN media_objects o ON o.hash=m.hash LEFT JOIN game_media_edits e USING(game_id, kind, slot)
            LEFT JOIN media_objects edited ON edited.hash=e.hash WHERE m.game_id=$game ORDER BY m.kind, m.slot;
            """, connection);
        command.Parameters.AddWithValue("$game", gameId);
        using var reader = command.ExecuteReader();
        var items = new List<GameResource>();
        while (reader.Read())
        {
            long bytes = reader.GetInt64(3);
            string name = reader.GetString(2);
            bool edited = !reader.IsDBNull(5);
            bool usableEdit = edited && Present(reader.GetString(5), reader.GetInt64(6));
            bool original = Present(reader.GetString(4), bytes);
            items.Add(new GameResource((ResourceKind)reader.GetInt32(0), reader.GetInt32(1), name,
                usableEdit ? reader.GetInt64(6) : bytes, usableEdit || original)
            {
                Edited = edited, CanEdit = usableEdit || (original && bytes <= MaxPresentationImageBytes && ImageExtension(name) is not null),
                CommonsPage = reader.IsDBNull(7) ? null : reader.GetString(7)
            });
        }
        return items;
    }

    public PresentationImage? ReadPresentationImage(long gameId, ResourceKind kind, int slot = 0) => ReadImageForEdit(gameId, kind, slot)?.Image;

    /// <summary>
    /// The image shown for a resource. A disc without its own label (R7) uses the label of disc 1, as every disc did
    /// before each one could have its own.
    /// </summary>
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, (int Width, int Height)?> ImageSizes = new();

    /// <summary>
    /// The pixel size of the image shown for a resource, read from its header (the first bytes only) and kept by file,
    /// or null when it has none or the header cannot be read.
    /// </summary>
    public (int Width, int Height)? ImageSize(long gameId, ResourceKind kind)
    {
        if (FindPresentationSource(gameId, kind) is not { } source)
            return null;
        string path = Path.Combine(_objects, source.Hash);
        return ImageSizes.GetOrAdd(source.Hash, _ =>
        {
            try
            {
                using var stream = PortableResourceEncoding.Open(path, source.Size);
                var buffer = new byte[256 * 1024];
                int length = 0;
                while (length < buffer.Length)
                {
                    int read = stream.Read(buffer, length, buffer.Length - length);
                    if (read == 0)
                        break;
                    length += read;
                    if (MusicImageSize.Parse(buffer.AsSpan(0, length)) is { } early)
                        return early;
                }
                return MusicImageSize.Parse(buffer.AsSpan(0, length));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return null;
            }
        });
    }

    public PresentationSource? FindPresentationSource(long gameId, ResourceKind kind, int slot = 0)
    {
        using var connection = _database.Open();
        var found = ReadImageLinks(connection, null, gameId, kind, slot);
        if (found is null && slot > 0 && kind == ResourceKind.Disc)
            found = ReadImageLinks(connection, null, gameId, kind, 0);
        if (found is not { } links || ImageExtension(links.Name) is not { } extension)
            return null;
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);
        if (links.Edited is { } edit && AvailableImage(edit, links.EditedSize))
            return new PresentationSource(edit, links.EditedSize, ".png");
        return AvailableImage(links.Original, links.OriginalSize) ? new PresentationSource(links.Original, links.OriginalSize, extension) : null;
    }

    /// <summary>Opens the game's manual for reading, or null when it has none or its file is missing.</summary>
    public GameManual? OpenManual(long gameId, IManualRenderer? renderer = null)
    {
        ImageLinks? links;
        using (var connection = _database.Open())
            links = ReadImageLinks(connection, null, gameId, ResourceKind.Manual, 0);
        if (links is null)
            return null;
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);
        if (!Present(links.Original, links.OriginalSize))
            return null;
        string path = Path.Combine(_objects, links.Original);
        return GameManual.Open(links.Name, () => PortableResourceEncoding.Open(path, links.OriginalSize), links.OriginalSize, renderer);
    }

    /// <summary>The largest music file the presentation loads whole into memory.</summary>
    public const long MusicLimit = 64L * 1024 * 1024;

    /// <summary>
    /// The game's first music file as its lower-case extension and bytes, or null when it has none, its file is missing,
    /// or it is larger than <see cref="MusicLimit"/>.
    /// </summary>
    public (string Extension, byte[] Bytes)? ReadMusic(long gameId)
    {
        ImageLinks? links;
        using (var connection = _database.Open())
            links = ReadImageLinks(connection, null, gameId, ResourceKind.Music, 0);
        if (links is null || links.OriginalSize > MusicLimit)
            return null;
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);
        if (!Present(links.Original, links.OriginalSize))
            return null;
        using var stream = PortableResourceEncoding.Open(Path.Combine(_objects, links.Original), links.OriginalSize);
        using var copy = new MemoryStream((int)links.OriginalSize);
        stream.CopyTo(copy);
        return (Path.GetExtension(links.Name).ToLowerInvariant(), copy.ToArray());
    }

    public int GetManualPage(long profileId, long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT page FROM manual_positions WHERE profile_id=$profile AND game_id=$game;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    public void SaveManualPage(long profileId, long gameId, int page)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO manual_positions(profile_id, game_id, page) VALUES($profile, $game, $page)
            ON CONFLICT(profile_id, game_id) DO UPDATE SET page=excluded.page;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$page", page);
        command.ExecuteNonQuery();
    }

    public PresentationImage? ReadPresentationSource(PresentationSource source)
    {
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);
        return ReadImageObject(source.Hash, source.Size, source.Extension);
    }

    public ResourceEditSource? ReadImageForEdit(long gameId, ResourceKind kind, int slot)
    {
        using var connection = _database.Open();
        if (ReadImageLinks(connection, null, gameId, kind, slot) is not { } links)
            return null;
        string? extension = ImageExtension(links.Name);
        if (extension is null)
            return null;
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);
        var image = (links.Edited is null ? null : ReadImageObject(links.Edited, links.EditedSize, ".png"))
            ?? ReadImageObject(links.Original, links.OriginalSize, extension);
        return image is null ? null : new ResourceEditSource(image, links.Original, links.Edited);
    }

    public bool SaveImageEdit(long gameId, ResourceKind kind, int slot, ResourceEditSource expected, byte[] png)
    {
        ValidatePng(png);
        return UpdateImageEdit(gameId, kind, slot, expected, png);
    }

    public bool SaveCoverParts(long gameId, ResourceEditSource expected, byte[] front, byte[] spine, byte[] back, bool replaceExisting)
    {
        ValidatePng(front);
        ValidatePng(spine);
        ValidatePng(back);
        using (var connection = _database.Open())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            var links = ReadImageLinks(connection, transaction, gameId, ResourceKind.FullCover, 0);
            if (links is null || links.Original != expected.OriginalHash || links.Edited != expected.EditedHash)
                return false;
            if (!replaceExisting && (ReadImageLinks(connection, transaction, gameId, ResourceKind.FrontCover, 0) is not null
                || ReadImageLinks(connection, transaction, gameId, ResourceKind.Spine, 0) is not null
                || ReadImageLinks(connection, transaction, gameId, ResourceKind.BackCover, 0) is not null))
                return false;
            LinkPart(ResourceKind.FrontCover, "front.png", front);
            LinkPart(ResourceKind.Spine, "spine.png", spine);
            LinkPart(ResourceKind.BackCover, "back.png", back);
            transaction.Commit();

            void LinkPart(ResourceKind kind, string name, byte[] data)
            {
                using var input = new MemoryStream(data, writable: false);
                LinkFile(connection, transaction, gameId, kind, name, input);
            }
        }
        PruneAfterWrite();
        return true;
    }

    private static void ValidatePng(byte[] png)
    {
        ReadOnlySpan<byte> signature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (png.Length <= signature.Length || png.Length > MaxPresentationImageBytes || !png.AsSpan().StartsWith(signature))
            throw new ArgumentException("Expected a supported PNG image.", nameof(png));
    }

    public bool RestoreOriginalImage(long gameId, ResourceKind kind, int slot, ResourceEditSource expected) =>
        UpdateImageEdit(gameId, kind, slot, expected, null);

    private bool UpdateImageEdit(long gameId, ResourceKind kind, int slot, ResourceEditSource expected, byte[]? png)
    {
        using (var connection = _database.Open())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            var links = ReadImageLinks(connection, transaction, gameId, kind, slot);
            if (links is null || links.Original != expected.OriginalHash || links.Edited != expected.EditedHash || ImageExtension(links.Name) is null)
                return false;

            string? hash = null;
            if (png is not null)
            {
                using var input = new MemoryStream(png, writable: false);
                hash = StoreObject(connection, transaction, input);
            }
            else if (!Present(links.Original, links.OriginalSize))
                return false;

            using var command = new SqliteCommand(hash is null || hash == links.Original ? """
                DELETE FROM game_media_edits WHERE game_id=$game AND kind=$kind AND slot=$slot;
                """ : """
                INSERT INTO game_media_edits(game_id, kind, slot, hash) VALUES($game, $kind, $slot, $hash)
                ON CONFLICT(game_id, kind, slot) DO UPDATE SET hash=excluded.hash;
                """, connection, transaction);
            BindSlot(command, gameId, kind, slot);
            if (hash is not null && hash != links.Original)
                command.Parameters.AddWithValue("$hash", hash);
            command.ExecuteNonQuery();
            Interlocked.Increment(ref _version);
            transaction.Commit();
        }
        PruneAfterWrite();
        return true;
    }

    private sealed record ImageLinks(string Name, string Original, long OriginalSize, string? Edited, long EditedSize);

    private static ImageLinks? ReadImageLinks(SqliteConnection connection, SqliteTransaction? transaction, long gameId, ResourceKind kind, int slot)
    {
        using var command = new SqliteCommand("""
            SELECT m.original_name, m.hash, o.bytes, e.hash, edited.bytes FROM game_media m
            JOIN media_objects o ON o.hash=m.hash LEFT JOIN game_media_edits e USING(game_id, kind, slot)
            LEFT JOIN media_objects edited ON edited.hash=e.hash WHERE m.game_id=$game AND m.kind=$kind AND m.slot=$slot;
            """, connection, transaction);
        BindSlot(command, gameId, kind, slot);
        using var reader = command.ExecuteReader();
        return reader.Read() ? new ImageLinks(reader.GetString(0), reader.GetString(1), reader.GetInt64(2),
            reader.IsDBNull(3) ? null : reader.GetString(3), reader.IsDBNull(4) ? 0 : reader.GetInt64(4)) : null;
    }

    private static void BindSlot(SqliteCommand command, long gameId, ResourceKind kind, int slot)
    {
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$kind", (int)kind);
        command.Parameters.AddWithValue("$slot", slot);
    }

    private PresentationImage? ReadImageObject(string hash, long bytes, string extension)
    {
        if (!AvailableImage(hash, bytes))
            return null;
        try
        {
            using var file = PortableResourceEncoding.Open(Path.Combine(_objects, hash), bytes);
            var data = new byte[(int)bytes];
            try
            {
                file.ReadExactly(data);
                if (!file.CanSeek && (file.ReadByte() != -1 || Convert.ToHexString(SHA256.HashData(data)) != hash))
                    return null;
            }
            catch (InvalidOperationException) when (!file.CanSeek) { return null; }
            return new PresentationImage(extension, data);
        }
        catch (InvalidDataException) { return null; }
        catch (EndOfStreamException) { return null; }
        catch (FileNotFoundException) { return null; }
    }

    private bool AvailableImage(string hash, long bytes) => bytes is > 0 and <= MaxPresentationImageBytes && Present(hash, bytes);

    public ResourceUsage Usage(LauncherInterface interfaces = LauncherInterface.All, long? gameId = null, string? platform = null,
        ResourceKind? kind = null, ResourcePreferences? preferences = null)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            WITH resource_refs AS (SELECT game_id,kind,hash FROM game_media UNION ALL SELECT game_id,kind,hash FROM game_media_edits)
            SELECT o.hash, o.bytes, m.kind FROM resource_refs m JOIN media_objects o ON o.hash=m.hash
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
        long savings = 0;
        while (reader.Read())
        {
            string hash = reader.GetString(0);
            long bytes = reader.GetInt64(1);
            if (!(preferences ?? ResourcePreferences.Default).Allows(interfaces, (ResourceKind)reader.GetInt32(2)) || !seen.Add(hash))
                continue;
            if (FindObject(hash, bytes) is { } file)
            {
                total += bytes;
                savings += bytes - StoredLength(file);
            }
            else
                missing++;
        }
        return new ResourceUsage(total, seen.Count - missing, missing) { CompressionSavings = savings };
    }

    /// <summary>
    /// R14: stored bytes per resource type. A file shared by several types or games counts once, in the first type
    /// (by type order) that uses it, so the parts add up to <see cref="Usage"/> without filters.
    /// </summary>
    public IReadOnlyList<ResourceKindUsage> UsageByKind()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            WITH resource_refs AS (SELECT kind,hash FROM game_media UNION ALL SELECT kind,hash FROM game_media_edits)
            SELECT o.hash, o.bytes, min(m.kind) FROM resource_refs m JOIN media_objects o ON o.hash=m.hash GROUP BY o.hash;
            """, connection);
        using var reader = command.ExecuteReader();
        var totals = new Dictionary<ResourceKind, (long Bytes, int Files)>();
        while (reader.Read())
        {
            string hash = reader.GetString(0);
            long bytes = reader.GetInt64(1);
            if (FindObject(hash, bytes) is null)
                continue;
            var kind = (ResourceKind)reader.GetInt32(2);
            var (sum, files) = totals.GetValueOrDefault(kind);
            totals[kind] = (sum + bytes, files + 1);
        }
        return totals.Select(pair => new ResourceKindUsage(pair.Key, pair.Value.Bytes, pair.Value.Files))
            .OrderByDescending(item => item.Bytes).ThenBy(item => item.Kind).ToArray();
    }

    /// <summary>R14: the largest stored resources, each file once (with the first game and type that use it).</summary>
    public IReadOnlyList<LargeResource> Largest(int limit = 20)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            WITH resource_refs AS (SELECT game_id,kind,hash FROM game_media UNION ALL SELECT game_id,kind,hash FROM game_media_edits)
            SELECT o.hash, o.bytes, m.game_id, g.title, g.platform, m.kind, count(DISTINCT m.game_id)
            FROM resource_refs m JOIN media_objects o ON o.hash=m.hash JOIN games g ON g.id=m.game_id
            GROUP BY o.hash ORDER BY o.bytes DESC, g.title COLLATE NOCASE;
            """, connection);
        using var reader = command.ExecuteReader();
        var found = new List<LargeResource>();
        while (reader.Read() && found.Count < limit)
        {
            string hash = reader.GetString(0);
            long bytes = reader.GetInt64(1);
            if (FindObject(hash, bytes) is null)
                continue;
            found.Add(new LargeResource(reader.GetInt64(2), reader.GetString(3), reader.GetString(4), (ResourceKind)reader.GetInt32(5), bytes,
                reader.GetInt32(6)));
        }
        return found;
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
        Interlocked.Increment(ref _version);
        PruneAfterWrite();
    }

    public ResourceCleanup OptimizeStoredResources(CancellationToken cancellation = default)
    {
        using var connection = _database.Open();
        bool portable = ReadPortablePreference(connection, null);
        using var command = new SqliteCommand("""
            SELECT hash,bytes FROM media_objects
            WHERE hash IN (SELECT hash FROM game_media UNION SELECT hash FROM game_media_edits);
            """, connection);
        var objects = new List<(string Hash, long Length)>();
        using (var rows = command.ExecuteReader())
            while (rows.Read())
                if (ResourceFileCompression.Eligible(rows.GetInt64(1)))
                    objects.Add((rows.GetString(0), rows.GetInt64(1)));

        int count = 0;
        long savings = 0;
        foreach (var (hash, length) in objects)
        {
            cancellation.ThrowIfCancellationRequested();
            using var transaction = connection.BeginTransaction(deferred: false);
            VerifyDirectory(_mediaRoot);
            VerifyDirectory(_objects);
            if (FindObject(hash, length) is not { } file || file.Length != length
                || (!portable && file.Attributes.HasFlag(FileAttributes.Compressed)))
                continue;
            long saved = CompressExisting(file, length, hash, portable);
            transaction.Commit();
            if (saved > 0)
            {
                count++;
                savings += saved;
            }
        }
        return new ResourceCleanup(count, savings);
    }

    private long CompressExisting(FileInfo file, long length, string hash, bool portable)
    {
        if (!HasFreeSpace(length))
            return 0;

        string staged = Path.Combine(_objects, Guid.NewGuid().ToString("N") + ".stage");
        try
        {
            using (var input = File.Open(file.FullName, FileMode.Open, FileAccess.Read, FileShare.Read))
                WriteStaged(staged, input, portable);
            long saved = StoredLength(file) - StoredLength(new FileInfo(staged));
            if (saved > 0)
            {
                if (!MatchesObject(staged, length, hash))
                    return 0;
                try { File.Move(staged, file.FullName, overwrite: true); }
                catch (IOException) { return 0; }
                catch (UnauthorizedAccessException) { return 0; }
            }
            return Math.Max(0, saved);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    public ResourceCleanup Prune()
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        VerifyDirectory(_mediaRoot);
        VerifyDirectory(_objects);

        var referenced = new HashSet<string>(StringComparer.Ordinal);
        using (var query = new SqliteCommand("SELECT hash FROM game_media UNION SELECT hash FROM game_media_edits;", connection, transaction))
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
                long length = StoredLength(file);
                file.Delete();
                count++;
                bytes += length;
            }
        }

        using var clean = new SqliteCommand("""
            DELETE FROM media_objects WHERE NOT EXISTS (SELECT 1 FROM game_media WHERE game_media.hash=media_objects.hash)
              AND NOT EXISTS (SELECT 1 FROM game_media_edits WHERE game_media_edits.hash=media_objects.hash);
            """, connection, transaction);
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

    private string StoreObject(SqliteConnection connection, SqliteTransaction transaction, Stream input)
    {
        string hash = Convert.ToHexString(SHA256.HashData(input));
        EnsureObjectDirectory();
        using var add = new SqliteCommand("INSERT INTO media_objects VALUES($hash, $bytes) ON CONFLICT(hash) DO NOTHING;", connection, transaction);
        add.Parameters.AddWithValue("$hash", hash);
        add.Parameters.AddWithValue("$bytes", input.Length);
        add.ExecuteNonQuery();
        WriteObject(hash, input, ReadPortablePreference(connection, transaction));
        return hash;
    }

    private void WriteObject(string hash, Stream input, bool portable)
    {
        string final = Path.Combine(_objects, hash);
        if (File.Exists(final))
        {
            var attributes = File.GetAttributes(final);
            if (attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Unexpected link in the resource folder.");
            if (MatchesObject(final, input.Length, hash))
                return;
        }

        if (!HasFreeSpace(input.Length))
            throw new IOException("Insufficient free space.");

        string staged = Path.Combine(_objects, Guid.NewGuid().ToString("N") + ".stage");
        try
        {
            if (WriteStaged(staged, input, portable) && !MatchesObject(staged, input.Length, hash))
                throw new InvalidDataException("Could not verify the portable resource.");
            File.Move(staged, final, overwrite: true);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    private static bool WriteStaged(string staged, Stream input, bool portable)
    {
        input.Position = 0;
        using var output = File.Open(staged, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        if (ResourceFileCompression.Eligible(input.Length) && (portable || !ResourceFileCompression.EnableOnNewFile(output.SafeFileHandle, input.Length)))
        {
            PortableResourceEncoding.Encode(input, output);
            if (output.Position < input.Length)
            {
                output.Flush(flushToDisk: true);
                return true;
            }
            output.SetLength(0);
            output.Position = input.Position = 0;
        }
        input.CopyTo(output);
        output.Flush(flushToDisk: true);
        return false;
    }

    private bool HasFreeSpace(long length)
    {
        string root = Path.GetPathRoot(_objects)!;
        return root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).AvailableFreeSpace >= length;
    }

    private static bool MatchesObject(string path, long length, string hash)
    {
        try
        {
            using var existing = PortableResourceEncoding.Open(path, length);
            try { return PortableResourceEncoding.Matches(existing, length, hash); }
            catch (InvalidOperationException) when (!existing.CanSeek) { return false; }
        }
        catch (InvalidDataException) { return false; }
        catch (EndOfStreamException) { return false; }
    }

    private static long StoredLength(FileInfo file) => file.Length - ResourceFileCompression.SavedBytes(file, file.Length);

    private bool Present(string hash, long bytes) => FindObject(hash, bytes) is not null;

    private FileInfo? FindObject(string hash, long bytes)
    {
        if (!IsHash(hash))
            return null;
        var file = new FileInfo(Path.Combine(_objects, hash));
        return file.Exists && !file.Attributes.HasFlag(FileAttributes.ReparsePoint)
            && (file.Length == bytes || PortableResourceEncoding.IsCandidate(file, bytes)) ? file : null;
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

    private static string? ImageExtension(string name)
    {
        string extension = Path.GetExtension(name).ToLowerInvariant();
        return extension is ".png" or ".jpg" or ".jpeg" or ".webp" or ".bmp" ? extension : null;
    }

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
            // A song downloaded from YouTube comes as Opus in WebM; LibVLC plays it.
            ResourceKind.Music => extension is ".flac" or ".wav" or ".mp3" or ".ogg" or ".m4a" or ".aac" or ".webm" or ".opus",
            _ => image
        };
    }

    private const LauncherInterface Consoles = LauncherInterface.Spectrum | LauncherInterface.Towers | LauncherInterface.Plaza | LauncherInterface.Cube | LauncherInterface.Ship | LauncherInterface.Bubbles;

    public static bool Uses(LauncherInterface interfaces, ResourceKind kind) => kind switch
    {
        ResourceKind.Icon => (interfaces & (LauncherInterface.Grid | LauncherInterface.Panel | LauncherInterface.Wii | LauncherInterface.Spiral | Consoles)) != 0,
        ResourceKind.Card => (interfaces & LauncherInterface.Xmb) != 0,
        ResourceKind.Background => (interfaces & (LauncherInterface.Grid | LauncherInterface.Xmb | LauncherInterface.Wii | Consoles)) != 0,
        _ => interfaces != 0
    };
}
