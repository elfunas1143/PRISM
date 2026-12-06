using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum GameSource { Windows = 1, Rom = 2, Cloud = 3, Steam = 4 }

public enum GameAvailability { LocalFile, MissingFile, SavedLink, Installed, NotInstalled }

public sealed record GameEntry(long Id, GameSource Source, string Location, string Title, string Platform, string Edition)
{
    public uint? SteamAppId { get; init; }
    public string? InstallPath { get; init; }
    public GameAvailability Availability => Source switch
    {
        GameSource.Cloud => GameAvailability.SavedLink,
        GameSource.Steam => Directory.Exists(InstallPath) ? GameAvailability.Installed : GameAvailability.NotInstalled,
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

        string location = RequireAbsolutePath(folder);
        if (!Directory.Exists(location))
            throw new DirectoryNotFoundException();
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        var imports = Directory.EnumerateFiles(location, "*", options)
            .Where(path => allowed.Contains(Path.GetExtension(path).TrimStart('.')))
            .Select(path => new GameImport(GameSource.Rom, path, platform));
        return ImportMany(imports);
    }

    public GamePage ListPage(string search = "", int page = 0, GameSource? source = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT g.id, g.source, g.location, g.title, g.platform, g.edition, s.app_id, s.install_path
            FROM games g LEFT JOIN steam_installations s ON s.game_id=g.id
            WHERE instr(title_key, $search) > 0
              AND ($source IS NULL OR $source = CASE WHEN s.app_id IS NULL THEN g.source ELSE 4 END)
            ORDER BY title_key, id LIMIT $limit OFFSET $offset;
            """, connection);
        command.Parameters.AddWithValue("$search", Fold(search.Trim()));
        command.Parameters.AddWithValue("$source", source is null ? DBNull.Value : (int)source.Value);
        command.Parameters.AddWithValue("$limit", PageSize + 1);
        command.Parameters.AddWithValue("$offset", (long)page * PageSize);
        var entries = ReadEntries(command);
        bool hasMore = entries.Count > PageSize;
        if (hasMore)
            entries.RemoveAt(PageSize);
        return new GamePage(entries, hasMore);
    }

    public IReadOnlyList<GameEntry> ListByPlatform(string platform)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT g.id, g.source, g.location, g.title, g.platform, g.edition, s.app_id, s.install_path
            FROM games g LEFT JOIN steam_installations s ON s.game_id=g.id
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
            entries.Add(new GameEntry(reader.GetInt64(0), app is null ? (GameSource)reader.GetInt32(1) : GameSource.Steam,
                reader.GetString(2), reader.GetString(3), reader.GetString(4), reader.GetString(5))
            {
                SteamAppId = app, InstallPath = reader.IsDBNull(7) ? null : reader.GetString(7)
            });
        }
        return entries;
    }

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

    private ImportResult ImportMany(IEnumerable<GameImport> imports)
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
