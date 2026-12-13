using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum GameSource { Windows = 1, Rom = 2, Cloud = 3, Steam = 4, Epic = 5 }

public enum GameAvailability { LocalFile, MissingFile, SavedLink, Installed, NotInstalled }
public enum GameStatus { Pending, Playing, Completed, Abandoned }
public sealed record PersonalGameDetails(bool Favorite = false, int? Rating = null, GameStatus Status = GameStatus.Pending);

public sealed record GameEntry(long Id, GameSource Source, string Location, string Title, string Platform, string Edition)
{
    public uint? SteamAppId { get; init; }
    public string? EpicProductKey { get; init; }
    public string? InstallPath { get; init; }
    public PersonalGameDetails Personal { get; init; } = new();
    public GameAvailability Availability => Source switch
    {
        GameSource.Cloud => GameAvailability.SavedLink,
        GameSource.Steam or GameSource.Epic => Directory.Exists(InstallPath) ? GameAvailability.Installed : GameAvailability.NotInstalled,
        _ => File.Exists(Location) ? GameAvailability.LocalFile : GameAvailability.MissingFile
    };
}

public sealed record GameImport(GameSource Source, string Location, string Platform, string Edition = "", string? Title = null);

public sealed record ImportResult(int Added, int AlreadyPresent);

public sealed record GamePage(IReadOnlyList<GameEntry> Entries, bool HasMore);

public sealed class LibraryStore
{
    public const int PageSize = 25;
    private const int TextLimit = 160;
    private readonly LauncherDatabase _database;

    internal LibraryStore(LauncherDatabase database) => _database = database;

    public ImportResult Import(GameImport game) => ImportMany([game]);

    public ImportResult ScanRomFolder(string folder, string platform, string extensions, bool includeSubfolders)
    {
        var allowed = extensions.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => value.TrimStart('.')).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (allowed.Count == 0 || allowed.Any(value => value.Length == 0 || !value.All(char.IsAsciiLetterOrDigit)))
            throw new ArgumentException("Invalid extensions.", nameof(extensions));
        NormalizeRequired(platform, nameof(platform));
        return ImportMany(EnumerateFolder(folder, includeSubfolders)
            .Where(path => allowed.Contains(Path.GetExtension(path).TrimStart('.')))
            .Select(path => new GameImport(GameSource.Rom, path, platform)));
    }

    /// <summary>Scans a folder for the games of a known console, by its own extensions or file names.</summary>
    public ImportResult ScanRomFolder(string folder, RomPlatform platform, bool includeSubfolders) =>
        ImportMany(EnumerateFolder(folder, includeSubfolders)
            .Where(platform.Matches)
            .Select(path => new GameImport(GameSource.Rom, path, platform.Name, Title: platform.TitleFor(path))));

    private static IEnumerable<string> EnumerateFolder(string folder, bool includeSubfolders)
    {
        string location = RequireAbsolutePath(folder);
        if (!Directory.Exists(location))
            throw new DirectoryNotFoundException();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        return Directory.EnumerateFiles(location, "*", options);
    }

    public GamePage ListPage(string search = "", int page = 0, GameSource? source = null, long? profileId = null,
        bool favoriteOnly = false, GameStatus? status = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        if (profileId is null && (favoriteOnly || status is not null))
            throw new ArgumentException("Personal filters require a profile.", nameof(profileId));
        if (status is { } filterStatus && !Enum.IsDefined(filterStatus))
            throw new ArgumentOutOfRangeException(nameof(status));
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT g.id, g.source, g.location, g.title, g.platform, g.edition, s.app_id, coalesce(s.install_path,e.install_path),
                e.product_key, p.favorite, p.rating, p.status
            FROM games g LEFT JOIN steam_installations s ON s.game_id=g.id
            LEFT JOIN epic_installations e ON e.game_id=g.id
            LEFT JOIN profile_game_preferences p ON p.game_id=g.id AND p.profile_id=$profile
            WHERE instr(title_key, $search) > 0
              AND ($source IS NULL OR $source = CASE WHEN s.app_id IS NOT NULL THEN 4 WHEN e.product_key IS NOT NULL THEN 5 ELSE g.source END)
              AND ($favorite=0 OR p.favorite=1)
              AND ($status IS NULL OR coalesce(p.status, 0)=$status)
            ORDER BY title_key, g.id LIMIT $limit OFFSET $offset;
            """, connection);
        command.Parameters.AddWithValue("$search", Fold(search.Trim()));
        command.Parameters.AddWithValue("$source", source is null ? DBNull.Value : (int)source.Value);
        command.Parameters.AddWithValue("$profile", (object?)profileId ?? DBNull.Value);
        command.Parameters.AddWithValue("$favorite", favoriteOnly);
        command.Parameters.AddWithValue("$status", status is null ? DBNull.Value : (int)status.Value);
        command.Parameters.AddWithValue("$limit", PageSize + 1);
        command.Parameters.AddWithValue("$offset", (long)page * PageSize);
        var entries = ReadEntries(command);
        bool hasMore = entries.Count > PageSize;
        if (hasMore)
            entries.RemoveAt(PageSize);
        return new GamePage(entries, hasMore);
    }

    public PersonalGameDetails GetPersonalDetails(long profileId, long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT favorite, rating, status FROM profile_game_preferences WHERE profile_id=$profile AND game_id=$game;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadPersonal(reader, 0) : new();
    }

    public void SavePersonalDetails(long profileId, long gameId, PersonalGameDetails details)
    {
        if (!Enum.IsDefined(details.Status) || details.Rating is < 1 or > 5)
            throw new ArgumentException("Invalid personal game details.", nameof(details));
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO profile_game_preferences(profile_id, game_id, favorite, rating, status)
            VALUES($profile, $game, $favorite, $rating, $status)
            ON CONFLICT(profile_id, game_id) DO UPDATE SET
                favorite=excluded.favorite, rating=excluded.rating, status=excluded.status;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$favorite", details.Favorite);
        command.Parameters.AddWithValue("$rating", (object?)details.Rating ?? DBNull.Value);
        command.Parameters.AddWithValue("$status", (int)details.Status);
        command.ExecuteNonQuery();
    }

    /// <summary>Every game with this profile's personal details, ordered by title.</summary>
    public IReadOnlyList<GameEntry> ListAll(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT g.id, g.source, g.location, g.title, g.platform, g.edition, s.app_id, coalesce(s.install_path,e.install_path),
                e.product_key, p.favorite, p.rating, p.status
            FROM games g LEFT JOIN steam_installations s ON s.game_id=g.id
            LEFT JOIN epic_installations e ON e.game_id=g.id
            LEFT JOIN profile_game_preferences p ON p.game_id=g.id AND p.profile_id=$profile
            ORDER BY title_key, g.id;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        return ReadEntries(command);
    }

    public IReadOnlyList<GameEntry> ListByPlatform(string platform)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT g.id, g.source, g.location, g.title, g.platform, g.edition, s.app_id, coalesce(s.install_path,e.install_path), e.product_key
            FROM games g LEFT JOIN steam_installations s ON s.game_id=g.id
            LEFT JOIN epic_installations e ON e.game_id=g.id
            WHERE platform_key=$platform ORDER BY title_key, g.id;
            """, connection);
        command.Parameters.AddWithValue("$platform", Fold(platform.Trim()));
        return ReadEntries(command);
    }

    private static List<GameEntry> ReadEntries(SqliteCommand command)
    {
        using var reader = command.ExecuteReader();
        var entries = new List<GameEntry>();
        while (reader.Read())
        {
            uint? app = reader.IsDBNull(6) ? null : (uint)reader.GetInt64(6);
            string? epic = reader.IsDBNull(8) ? null : reader.GetString(8);
            var source = app is not null ? GameSource.Steam : epic is not null ? GameSource.Epic : (GameSource)reader.GetInt32(1);
            entries.Add(new GameEntry(reader.GetInt64(0), source,
                reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5))
            {
                SteamAppId = app, EpicProductKey = epic, InstallPath = reader.IsDBNull(7) ? null : reader.GetString(7),
                Personal = reader.FieldCount > 9 && !reader.IsDBNull(9) ? ReadPersonal(reader, 9) : new()
            });
        }
        return entries;
    }

    private static PersonalGameDetails ReadPersonal(SqliteDataReader reader, int offset) => new(
        reader.GetBoolean(offset), reader.IsDBNull(offset + 1) ? null : reader.GetInt32(offset + 1),
        (GameStatus)reader.GetInt32(offset + 2));

    public void UpdateTitle(long id, string title)
    {
        title = NormalizeRequired(title, nameof(title));
        using var connection = _database.Open();
        using var command = new SqliteCommand("UPDATE games SET title=$title, title_key=$key WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$key", Fold(title));
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
    }

    /// <summary>
    /// Removes a game from the library (R2). Its resources, sessions, personal data, videos, soundtracks and places in
    /// folders and shelves go with it (every table refers to the game with ON DELETE CASCADE). Nothing is uninstalled:
    /// the game's files, its store and its own installation are not touched.
    /// </summary>
    public void Remove(long id)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM games WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", id);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
    }

    public IReadOnlyList<string> ListPlatforms()
        => CountByPlatform().Select(platform => platform.Name).ToArray();

    public IReadOnlyList<(string Name, int Count)> CountByPlatform()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT min(platform), count(*) FROM games GROUP BY platform_key ORDER BY platform_key;", connection);
        using var reader = command.ExecuteReader();
        var platforms = new List<(string Name, int Count)>();
        while (reader.Read())
            platforms.Add((reader.GetString(0), reader.GetInt32(1)));
        return platforms;
    }

    /// <summary>Imports many games in one transaction (scans and the performance benchmark).</summary>
    public ImportResult ImportMany(IEnumerable<GameImport> imports)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        var automatic = MetadataStore.ReadMode(connection, transaction) == MetadataMode.Automatic
            ? ProfileStore.GetActiveProfile(connection, transaction) : null;
        using var command = new SqliteCommand("""
            INSERT INTO games (source, location, location_key, title, title_key, platform, platform_key, edition, edition_key)
            VALUES ($source, $location, $locationKey, $title, $titleKey, $platform, $platformKey, $edition, $editionKey)
            ON CONFLICT(source, location_key, platform_key, edition_key) DO NOTHING
            RETURNING id;
            """, connection, transaction);
        int added = 0;
        int existing = 0;
        foreach (GameImport input in imports)
        {
            var (location, locationKey, defaultTitle) = ValidateLocation(input);
            string title = NormalizeRequired(string.IsNullOrWhiteSpace(input.Title) ? defaultTitle : input.Title, nameof(input.Title));
            string platform = input.Source == GameSource.Windows ? "Windows" : NormalizeRequired(input.Platform, nameof(input.Platform));
            string edition = input.Edition.Trim();
            if (edition.Length > TextLimit)
                throw new ArgumentException("Invalid edition.", nameof(input.Edition));

            command.Parameters.Clear();
            command.Parameters.AddWithValue("$source", (int)input.Source);
            command.Parameters.AddWithValue("$location", location);
            command.Parameters.AddWithValue("$locationKey", locationKey);
            command.Parameters.AddWithValue("$title", title);
            command.Parameters.AddWithValue("$titleKey", Fold(title));
            command.Parameters.AddWithValue("$platform", platform);
            command.Parameters.AddWithValue("$platformKey", Fold(platform));
            command.Parameters.AddWithValue("$edition", edition);
            command.Parameters.AddWithValue("$editionKey", Fold(edition));
            if (command.ExecuteScalar() is long id)
            {
                added++;
                if (automatic is not null && (input.Source != GameSource.Cloud || !string.IsNullOrWhiteSpace(input.Title)))
                    MetadataStore.Queue(connection, transaction, id, title, automatic.Settings.Language, manual: false);
            }
            else
                existing++;
        }
        transaction.Commit();
        return new ImportResult(added, existing);
    }

    private static (string Location, string Key, string DefaultTitle) ValidateLocation(GameImport input)
    {
        if (input.Source is not (GameSource.Windows or GameSource.Rom or GameSource.Cloud))
            throw new ArgumentOutOfRangeException(nameof(input.Source));

        if (input.Source == GameSource.Cloud)
        {
            if (!Uri.TryCreate(input.Location.Trim(), UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                || uri.UserInfo.Length != 0 || uri.Host.Length == 0)
                throw new ArgumentException("An HTTP or HTTPS link is required.", nameof(input.Location));
            return (uri.AbsoluteUri, uri.AbsoluteUri, Shorten(uri.IdnHost));
        }

        string path = RequireAbsolutePath(input.Location);
        string extension = Path.GetExtension(path);
        if (input.Source == GameSource.Windows &&
            !extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
            !extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("An EXE or LNK is required.", nameof(input.Location));
        if (!File.Exists(path))
            throw new FileNotFoundException();

        string locationKey = OperatingSystem.IsWindows() ? path.ToUpperInvariant() : path;
        string name = Path.GetFileNameWithoutExtension(path);
        return (path, locationKey, Shorten(string.IsNullOrWhiteSpace(name) ? Path.GetFileName(path) : name));
    }

    private static string RequireAbsolutePath(string location)
    {
        string path = location.Trim();
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("An absolute path is required.", nameof(location));
        return Path.GetFullPath(path);
    }

    private static string NormalizeRequired(string value, string parameter)
    {
        string result = value.Trim();
        if (result.Length is < 1 or > TextLimit)
            throw new ArgumentException("Invalid text length.", parameter);
        return result;
    }

    internal static string Fold(string value) => value.Normalize().ToUpperInvariant();

    internal static string Shorten(string value)
    {
        if (value.Length <= TextLimit)
            return value;
        int length = char.IsHighSurrogate(value[TextLimit - 1]) ? TextLimit - 1 : TextLimit;
        return value[..length];
    }
}
