using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>
/// A named collection of a profile. Manual collections hold the games the user adds; automatic ones (with a filter)
/// update themselves from the library and also keep the games the user adds by hand (2026-12-15). Shelf shows each one
/// as a shelf, XMB as a category and the Grid as the games it shows.
/// </summary>
public sealed record UserCollection(long Id, string Name, GameFilter? Filter)
{
    public bool Automatic => Filter is not null;
}

public sealed class InvalidCollectionNameException(string reason) : ArgumentException(reason, "name");

public sealed class UserCollections
{
    public const int NameLimit = 80;
    public const int Limit = 500;
    private readonly LauncherDatabase _database;

    internal UserCollections(LauncherDatabase database) => _database = database;

    public IReadOnlyList<UserCollection> List(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT id, name, filter FROM user_collections WHERE profile_id=$profile ORDER BY name, id;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var collections = new List<UserCollection>();
        while (reader.Read())
            collections.Add(new UserCollection(reader.GetInt64(0), reader.GetString(1), reader.IsDBNull(2) ? null : ReadFilter(reader.GetString(2))));
        return collections;
    }

    public UserCollection? Get(long profileId, long collectionId) => List(profileId).FirstOrDefault(item => item.Id == collectionId);

    /// <summary>Creates a manual collection, or an automatic one when <paramref name="filter"/> is given.</summary>
    public long Create(long profileId, string name, GameFilter? filter)
    {
        name = ValidName(name);
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var count = new SqliteCommand("SELECT count(*) FROM user_collections WHERE profile_id=$profile;", connection, transaction))
        {
            count.Parameters.AddWithValue("$profile", profileId);
            if ((long)count.ExecuteScalar()! >= Limit)
                throw new InvalidCollectionNameException("limit");
        }
        using var command = new SqliteCommand("INSERT INTO user_collections(profile_id, name, filter) VALUES($profile, $name, $filter) RETURNING id;",
            connection, transaction);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$filter", (object?)filter?.ToJson() ?? DBNull.Value);
        long id;
        try
        {
            id = (long)command.ExecuteScalar()!;
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 19)
        {
            throw new InvalidCollectionNameException("duplicate");
        }
        transaction.Commit();
        return id;
    }

    /// <summary>Renames a collection or changes its filter. The games added by hand stay.</summary>
    public void Update(long profileId, long collectionId, string name, GameFilter? filter)
    {
        name = ValidName(name);
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand("UPDATE user_collections SET name=$name, filter=$filter WHERE id=$id AND profile_id=$profile;",
            connection, transaction);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$id", collectionId);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$filter", (object?)filter?.ToJson() ?? DBNull.Value);
        try
        {
            if (command.ExecuteNonQuery() == 0)
                throw new KeyNotFoundException("The collection does not exist.");
        }
        catch (SqliteException error) when (error.SqliteErrorCode == 19)
        {
            throw new InvalidCollectionNameException("duplicate");
        }
        transaction.Commit();
    }

    public void Delete(long profileId, long collectionId)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand("DELETE FROM shelf_rows WHERE profile_id=$profile AND shelf_key=$key;", connection, transaction);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$key", ShelfStore.CollectionKey(collectionId));
        command.Parameters.AddWithValue("$id", collectionId);
        command.ExecuteNonQuery();
        command.CommandText = "DELETE FROM shelf_game_positions WHERE profile_id=$profile AND shelf_key=$key;";
        command.ExecuteNonQuery();
        command.CommandText = "DELETE FROM user_collections WHERE id=$id AND profile_id=$profile;";
        command.ExecuteNonQuery();
        transaction.Commit();
    }

    /// <summary>
    /// Adds a game at the end of a collection of the profile, even one whose filter does not match it. A game already in
    /// the collection (added before or matched by its filter) is not added again: the result says whether it was added.
    /// </summary>
    public bool Add(long profileId, long collectionId, long gameId)
    {
        if (Get(profileId, collectionId) is not { } collection)
            throw new InvalidOperationException("Only collections of the profile receive games.");
        if (collection.Filter is { } filter && _database.Collections.List(profileId, filter).Any(game => game.Id == gameId))
            return false;
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT OR IGNORE INTO user_collection_games(collection_id, game_id, position)
            SELECT $id, $game, coalesce(max(position) + 1, 0) FROM user_collection_games WHERE collection_id=$id;
            """, connection);
        command.Parameters.AddWithValue("$id", collectionId);
        command.Parameters.AddWithValue("$game", gameId);
        return command.ExecuteNonQuery() == 1;
    }

    /// <summary>The games added by hand to a collection, in the order they were added.</summary>
    public IReadOnlyList<long> AddedGames(long collectionId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id FROM user_collection_games WHERE collection_id=$id ORDER BY position, game_id;", connection);
        command.Parameters.AddWithValue("$id", collectionId);
        using var reader = command.ExecuteReader();
        var games = new List<long>();
        while (reader.Read())
            games.Add(reader.GetInt64(0));
        return games;
    }

    public void Remove(long collectionId, long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM user_collection_games WHERE collection_id=$id AND game_id=$game;", connection);
        command.Parameters.AddWithValue("$id", collectionId);
        command.Parameters.AddWithValue("$game", gameId);
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// The games of a collection: the ones its filter matches (if it has one), then the ones added by hand in the order
    /// they were added, each game once.
    /// </summary>
    public IReadOnlyList<GameEntry> Games(long profileId, UserCollection collection, IReadOnlyList<GameEntry>? library = null)
    {
        var all = library ?? _database.Library.ListAll(profileId);
        var byId = all.ToDictionary(game => game.Id);
        var games = collection.Filter is { } filter ? _database.Collections.List(profileId, filter).ToList() : [];
        var seen = games.Select(game => game.Id).ToHashSet();
        int matched = games.Count;
        foreach (long id in AddedGames(collection.Id))
            if (seen.Add(id) && byId.TryGetValue(id, out var game))
                games.Add(game);
        // Games added by hand join the filter's games in title order, as one collection.
        return matched == 0 || matched == games.Count ? games
            : [.. games.OrderBy(game => game.Title, StringComparer.CurrentCultureIgnoreCase).ThenBy(game => game.Id)];
    }

    private static string ValidName(string name)
    {
        name = name.Trim();
        if (name.Length == 0 || name.Length > NameLimit || name.Any(char.IsControl))
            throw new InvalidCollectionNameException("name");
        return name;
    }

    private static GameFilter ReadFilter(string json)
    {
        try
        {
            return GameFilter.FromJson(json);
        }
        catch (Exception error) when (error is JsonException or ArgumentException)
        {
            return GameFilter.All;
        }
    }
}
