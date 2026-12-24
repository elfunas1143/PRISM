using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum GridNavigation { Pages, Horizontal, Vertical }
/// <summary>Icon size presets. The stored values of the first three are kept; see <see cref="GridTileSizes.Ordered"/>.</summary>
public enum GridTileSize { Small = 0, Medium = 1, Large = 2, ExtraSmall = 3, ExtraLarge = 4 }

/// <summary>
/// A combination of criteria. A game must match every criterion that has values, and within a criterion one value is enough.
/// </summary>
public sealed record GameFilter
{
    public const int ValueLimit = 50;
    public string[] Platforms { get; init; } = [];
    public string[] Genres { get; init; } = [];
    public string[] Franchises { get; init; } = [];
    public string[] Tags { get; init; } = [];
    public GameSource[] Sources { get; init; } = [];
    public GameStatus[] Statuses { get; init; } = [];
    /// <summary>Only games that can be played right away: an existing file, an installed store game or a saved link.</summary>
    public bool PlayableOnly { get; init; }
    public bool FavoritesOnly { get; init; }
    /// <summary>Only games this profile has launched, most recent first.</summary>
    public bool RecentOnly { get; init; }

    public static GameFilter All { get; } = new();

    public bool IsEmpty => Platforms.Length + Genres.Length + Franchises.Length + Tags.Length + Sources.Length + Statuses.Length == 0
        && !PlayableOnly && !FavoritesOnly && !RecentOnly;

    /// <summary>Only platforms chosen: the Shelf and the XMB already show the games by platform.</summary>
    public bool PlatformsOnly => Platforms.Length > 0 && (this with { Platforms = [] }).IsEmpty;

    public bool Equivalent(GameFilter other) => ToJson() == other.ToJson();

    public string ToJson() => JsonSerializer.Serialize(Normalize());

    public static GameFilter FromJson(string json) => (JsonSerializer.Deserialize<GameFilter>(json) ?? All).Normalize();

    /// <summary>Trims, removes duplicates and checks limits so stored filters are always valid.</summary>
    public GameFilter Normalize()
    {
        static string[] Text(string[]? values) => (values ?? []).Select(value => value.Trim()).Where(value => value.Length > 0)
            .GroupBy(LibraryStore.Fold).Select(group => group.First()).OrderBy(LibraryStore.Fold, StringComparer.Ordinal).ToArray();
        var result = this with
        {
            Platforms = Text(Platforms), Genres = Text(Genres), Franchises = Text(Franchises), Tags = Text(Tags),
            Sources = (Sources ?? []).Distinct().Order().ToArray(), Statuses = (Statuses ?? []).Distinct().Order().ToArray()
        };
        string[][] texts = [result.Platforms, result.Genres, result.Franchises, result.Tags];
        if (texts.Any(values => values.Length > ValueLimit || values.Any(value => value.Length > 160))
            || result.Sources.Length > ValueLimit || result.Sources.Any(source => !Enum.IsDefined(source))
            || result.Statuses.Any(status => !Enum.IsDefined(status)))
            throw new ArgumentException("Invalid game filter.");
        return result;
    }
}

/// <summary>Values present in the library for each text criterion.</summary>
public sealed record CollectionValues(IReadOnlyList<string> Platforms, IReadOnlyList<string> Genres,
    IReadOnlyList<string> Franchises, IReadOnlyList<string> Tags, IReadOnlyList<GameSource> Sources);

/// <summary>
/// The Grid of a profile. <see cref="CollectionId"/> is the named collection it shows (null: every game);
/// <see cref="Collection"/> is the unnamed filter used before 2026-12-15, adopted by <see cref="GameCollections.AdoptGridFilter"/>.
/// </summary>
public sealed record GridPreferences(GameFilter Collection, GridNavigation Navigation = GridNavigation.Pages,
    GridTileSize TileSize = GridTileSize.Medium)
{
    public GridAppearance Appearance { get; init; } = GridAppearance.Default;
    public long? CollectionId { get; init; }
}

public sealed class GameCollections
{
    private static readonly char[] Separators = [',', ';'];
    private readonly LauncherDatabase _database;

    internal GameCollections(LauncherDatabase database) => _database = database;

    public IReadOnlyList<GameEntry> List(long profileId, GameFilter filter)
    {
        filter = filter.Normalize();
        IEnumerable<GameEntry> games = _database.Library.ListAll(profileId);
        if (filter.Platforms.Length > 0)
        {
            var keys = filter.Platforms.Select(LibraryStore.Fold).ToHashSet();
            games = games.Where(game => keys.Contains(LibraryStore.Fold(game.Platform)));
        }
        if (filter.Sources.Length > 0)
            games = games.Where(game => filter.Sources.Contains(game.Source));
        if (filter.Statuses.Length > 0)
            games = games.Where(game => filter.Statuses.Contains(game.Personal.Status));
        if (filter.FavoritesOnly)
            games = games.Where(game => game.Personal.Favorite);
        if (filter.PlayableOnly)
            games = games.Where(game => game.Availability is GameAvailability.LocalFile or GameAvailability.Installed or GameAvailability.SavedLink);
        if (filter.Genres.Length + filter.Franchises.Length + filter.Tags.Length > 0)
        {
            var details = ReadDetails();
            games = games.Where(game => details.TryGetValue(game.Id, out var item)
                && Matches(filter.Genres, item.Genre) && Matches(filter.Franchises, item.Franchise) && Matches(filter.Tags, item.Tags));
        }
        if (!filter.RecentOnly)
            return games.ToArray();
        var recent = LastLaunches(profileId);
        return games.Where(game => recent.ContainsKey(game.Id)).OrderByDescending(game => recent[game.Id]).ThenBy(game => game.Id).ToArray();
    }

    public CollectionValues Values()
    {
        var games = _database.Library.ListAll(0);
        var details = ReadDetails().Values.ToArray();
        return new CollectionValues(Distinct(games.Select(game => game.Platform)),
            Distinct(details.SelectMany(item => Split(item.Genre))), Distinct(details.SelectMany(item => Split(item.Franchise))),
            Distinct(details.SelectMany(item => Split(item.Tags))), games.Select(game => game.Source).Distinct().Order().ToArray());
    }

    public GridPreferences GetGridPreferences(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT collection, navigation, tile_size, appearance, collection_id FROM grid_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        if (!reader.Read())
            return new GridPreferences(GameFilter.All);
        GameFilter collection;
        try
        {
            collection = GameFilter.FromJson(reader.GetString(0));
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            collection = GameFilter.All;
        }
        var navigation = (GridNavigation)reader.GetInt32(1);
        var size = (GridTileSize)reader.GetInt32(2);
        return new GridPreferences(collection, Enum.IsDefined(navigation) ? navigation : GridNavigation.Pages,
            Enum.IsDefined(size) ? size : GridTileSize.Medium)
        {
            Appearance = GridAppearance.FromJson(reader.GetString(3)), CollectionId = reader.IsDBNull(4) ? null : reader.GetInt64(4)
        };
    }

    public void SaveGridPreferences(long profileId, GridPreferences preferences)
    {
        if (!Enum.IsDefined(preferences.Navigation) || !Enum.IsDefined(preferences.TileSize))
            throw new ArgumentOutOfRangeException(nameof(preferences));
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO grid_preferences(profile_id, collection, navigation, tile_size, appearance, collection_id)
            VALUES($profile, $collection, $navigation, $size, $appearance,
                (SELECT id FROM user_collections WHERE id=$collectionId AND profile_id=$profile))
            ON CONFLICT(profile_id) DO UPDATE SET collection=excluded.collection, navigation=excluded.navigation, tile_size=excluded.tile_size,
                appearance=excluded.appearance, collection_id=excluded.collection_id;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$collection", preferences.Collection.ToJson());
        command.Parameters.AddWithValue("$navigation", (int)preferences.Navigation);
        command.Parameters.AddWithValue("$size", (int)preferences.TileSize);
        command.Parameters.AddWithValue("$appearance", (preferences.Appearance ?? GridAppearance.Default).ToJson());
        command.Parameters.AddWithValue("$collectionId", (object?)preferences.CollectionId ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Turns the unnamed filter the Grid used before 2026-12-15 into a named collection («Colección de la Cuadrícula»)
    /// and shows it. Returns whether something changed; a Grid already showing a named collection is left alone.
    /// </summary>
    public bool AdoptGridFilter(long profileId, string name)
    {
        var preferences = GetGridPreferences(profileId);
        if (preferences.Collection.IsEmpty)
            return false;
        long id = 0;
        if (preferences.CollectionId is null)
            for (int attempt = 1; id == 0; attempt++)
            {
                try
                {
                    id = _database.UserCollections.Create(profileId, attempt == 1 ? name : $"{name} {attempt}", preferences.Collection);
                }
                catch (InvalidCollectionNameException error) when (error.Message.StartsWith("duplicate", StringComparison.Ordinal) && attempt < 50)
                {
                }
            }
        SaveGridPreferences(profileId, preferences with { Collection = GameFilter.All, CollectionId = preferences.CollectionId ?? id });
        return true;
    }

    public static IEnumerable<string> Split(string value) =>
        value.Split(Separators, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    private static bool Matches(string[] wanted, string value) => wanted.Length == 0
        || Split(value).Select(LibraryStore.Fold).Intersect(wanted.Select(LibraryStore.Fold)).Any();

    private static string[] Distinct(IEnumerable<string> values) => values.Select(value => value.Trim()).Where(value => value.Length > 0)
        .GroupBy(LibraryStore.Fold).Select(group => group.First()).OrderBy(value => value, StringComparer.CurrentCultureIgnoreCase).ToArray();

    internal Dictionary<long, GameDetails> ReadDetails()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id, details FROM game_metadata;", connection);
        using var reader = command.ExecuteReader();
        var details = new Dictionary<long, GameDetails>();
        while (reader.Read())
        {
            try
            {
                if (JsonSerializer.Deserialize<GameDetails>(reader.GetString(1)) is { } item)
                    details[reader.GetInt64(0)] = item;
            }
            catch (JsonException) { }
        }
        return details;
    }

    public Dictionary<long, long> LastLaunches(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id, max(launched_at) FROM game_sessions WHERE profile_id=$profile GROUP BY game_id;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var launches = new Dictionary<long, long>();
        while (reader.Read())
            launches[reader.GetInt64(0)] = reader.GetInt64(1);
        return launches;
    }
}
