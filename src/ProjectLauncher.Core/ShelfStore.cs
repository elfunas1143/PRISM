using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>How the games of each shelf are ordered. Manual keeps the order the user arranged.</summary>
public enum ShelfGameOrder { Title, ReleaseYear, LastPlayed, Manual }

/// <summary>How the shelves themselves are ordered: platforms then collections alphabetically, or as arranged.</summary>
public enum ShelfRowOrder { Automatic, Manual }

public enum ShelfZoom { Near, Normal, Far }

/// <summary>Off keeps the chosen lighting; Clock follows the time of day; Day and Night fix one of them.</summary>
public enum ShelfDayCycle { Off, Clock, Day, Night }

public enum ShelfMaterial { Wood, Painted, Lacquer, Metal, Stone, Fabric }

/// <summary>The look of a surface: a colour, a material and optionally the user's own texture image.</summary>
public sealed record ShelfSurface(string Color, ShelfMaterial Material, string? Texture = null);

public sealed record ShelfPreferences
{
    public const float MinIntensity = 0.2f, MaxIntensity = 2f;
    public const int MinTemperature = 2700, MaxTemperature = 6500;

    public ShelfGameOrder Order { get; init; } = ShelfGameOrder.Title;
    public ShelfRowOrder RowOrder { get; init; } = ShelfRowOrder.Automatic;
    public ShelfZoom Zoom { get; init; } = ShelfZoom.Normal;
    public ShelfSurface Furniture { get; init; } = new("936344", ShelfMaterial.Wood);
    public ShelfSurface Walls { get; init; } = new("53483e", ShelfMaterial.Painted);
    public ShelfSurface Floor { get; init; } = new("5e4636", ShelfMaterial.Wood);
    public float LightIntensity { get; init; } = 1f;
    /// <summary>Colour temperature of the room light in kelvin.</summary>
    public int LightTemperature { get; init; } = 4200;
    public bool Shadows { get; init; } = true;
    public ShelfDayCycle DayCycle { get; init; } = ShelfDayCycle.Off;

    public static ShelfPreferences Default { get; } = new();

    public IEnumerable<string> Textures => new[] { Furniture.Texture, Walls.Texture, Floor.Texture }.OfType<string>();

    public ShelfPreferences Validated()
    {
        static ShelfSurface Surface(ShelfSurface? surface, ShelfSurface fallback)
        {
            surface ??= fallback;
            string color = surface.Color?.Trim().TrimStart('#').ToLowerInvariant() ?? "";
            if (color.Length != 6 || !int.TryParse(color, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _)
                || !Enum.IsDefined(surface.Material) || surface.Texture is { Length: 0 or > 200 })
                throw new ArgumentException("Invalid shelf surface.");
            return surface with { Color = color };
        }
        if (!Enum.IsDefined(Order) || !Enum.IsDefined(RowOrder) || !Enum.IsDefined(Zoom) || !Enum.IsDefined(DayCycle)
            || !(LightIntensity is >= MinIntensity and <= MaxIntensity) || LightTemperature is < MinTemperature or > MaxTemperature)
            throw new ArgumentException("Invalid shelf preferences.");
        return this with
        {
            Furniture = Surface(Furniture, Default.Furniture), Walls = Surface(Walls, Default.Walls), Floor = Surface(Floor, Default.Floor)
        };
    }
}

/// <summary>A shelf: a platform or a collection of the profile, with its games already in the profile's order.</summary>
public sealed record ShelfRow(string Key, string Name, UserCollection? Collection, IReadOnlyList<GameEntry> Games);

/// <summary>An item placed on the decorative base: an image or GIF, or a widget, with free position, scale and rotation.</summary>
/// <param name="X">Distance in millimetres from the left end of the base.</param>
/// <param name="Y">Height on the base, from 0 (bottom) to 1 (top).</param>
public sealed record ShelfDecoration(long Id, GridWidgetKind Kind, string? Media, float X, float Y, float Scale, float Rotation);

public sealed class ShelfStore
{
    public const int DecorationLimit = 200;
    public const float MaxDecorationX = 100000;
    private const string PlatformPrefix = "platform:";
    private const string CollectionPrefix = "collection:";
    private readonly LauncherDatabase _database;

    internal ShelfStore(LauncherDatabase database) => _database = database;

    public static string PlatformKey(string platform) => PlatformPrefix + LibraryStore.Fold(platform.Trim());
    public static string CollectionKey(long collectionId) => CollectionPrefix + collectionId.ToString(CultureInfo.InvariantCulture);

    public ShelfPreferences GetPreferences(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT settings FROM shelf_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteScalar() is not string json)
            return ShelfPreferences.Default;
        try
        {
            return (JsonSerializer.Deserialize<ShelfPreferences>(json) ?? ShelfPreferences.Default).Validated();
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return ShelfPreferences.Default;
        }
    }

    /// <summary>Saves the preferences; texture images must already be managed copies in <see cref="GridMedia"/>.</summary>
    public void SavePreferences(long profileId, ShelfPreferences preferences)
    {
        preferences = preferences.Validated();
        if (preferences.Textures.Any(texture => _database.GridMedia.PathOf(texture) is null))
            throw new ArgumentException("Unknown texture.", nameof(preferences));
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO shelf_preferences(profile_id, settings) VALUES($profile, $settings)
            ON CONFLICT(profile_id) DO UPDATE SET settings=excluded.settings;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$settings", JsonSerializer.Serialize(preferences));
        command.ExecuteNonQuery();
        _database.GridMedia.PruneUnused();
    }

    /// <summary>
    /// Every shelf of the profile: one per platform and one per collection, ordered as the profile chose, each with its
    /// games ordered by the profile's game order.
    /// </summary>
    public IReadOnlyList<ShelfRow> Rows(long profileId) => Rows(profileId, GetPreferences(profileId));

    internal IReadOnlyList<ShelfRow> Rows(long profileId, ShelfPreferences preferences)
    {
        var library = _database.Library.ListAll(profileId);
        var rows = library.GroupBy(game => PlatformKey(game.Platform))
            .Select(group => new ShelfRow(group.Key, group.First().Platform.Trim(), null, group.ToArray()))
            .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            .Concat(_database.UserCollections.List(profileId)
                .Select(collection => new ShelfRow(CollectionKey(collection.Id), collection.Name, collection,
                    _database.UserCollections.Games(profileId, collection, library))))
            .ToList();

        if (preferences.RowOrder == ShelfRowOrder.Manual)
        {
            var positions = Positions(profileId, "SELECT shelf_key, position FROM shelf_rows WHERE profile_id=$profile;");
            rows = rows.Select((row, index) => (row, index))
                .OrderBy(item => positions.TryGetValue(item.row.Key, out long position) ? position : long.MaxValue)
                .ThenBy(item => item.index).Select(item => item.row).ToList();
        }
        return OrderGames(profileId, preferences.Order, rows);
    }

    private IReadOnlyList<ShelfRow> OrderGames(long profileId, ShelfGameOrder order, List<ShelfRow> rows)
    {
        switch (order)
        {
            case ShelfGameOrder.ReleaseYear:
            {
                var details = _database.Collections.ReadDetails();
                int Year(GameEntry game) => details.TryGetValue(game.Id, out var item) ? ReleaseYear(item) ?? int.MaxValue : int.MaxValue;
                return rows.Select(row => row with { Games = row.Games.OrderBy(Year).ThenBy(Title).ThenBy(game => game.Id).ToArray() }).ToArray();
            }
            case ShelfGameOrder.LastPlayed:
            {
                var launches = _database.Collections.LastLaunches(profileId);
                return rows.Select(row => row with
                {
                    Games = row.Games.OrderByDescending(game => launches.GetValueOrDefault(game.Id, long.MinValue)).ThenBy(Title).ThenBy(game => game.Id).ToArray()
                }).ToArray();
            }
            case ShelfGameOrder.Manual:
            {
                var positions = GamePositions(profileId);
                return rows.Select(row => row with
                {
                    Games = row.Games.Select((game, index) => (game, index))
                        .OrderBy(item => positions.TryGetValue((row.Key, item.game.Id), out long position) ? position : long.MaxValue)
                        .ThenBy(item => item.index).Select(item => item.game).ToArray()
                }).ToArray();
            }
            default:
                // Platform shelves arrive by title; manual collections keep the order the games were added in.
                return rows.Select(row => row.Collection is { Automatic: false }
                    ? row with { Games = row.Games.OrderBy(Title).ThenBy(game => game.Id).ToArray() }
                    : row).ToArray();
        }
    }

    private static string Title(GameEntry game) => LibraryStore.Fold(game.Title);

    /// <summary>The first plausible year of the release date or year, or null when the metadata has none.</summary>
    public static int? ReleaseYear(GameDetails details)
    {
        foreach (string text in new[] { details.ReleaseYear, details.ReleaseDate })
        {
            for (int index = 0; index + 4 <= text.Length; index++)
            {
                if (int.TryParse(text.AsSpan(index, 4), NumberStyles.None, CultureInfo.InvariantCulture, out int year) && year is >= 1950 and <= 2200
                    && (index == 0 || !char.IsDigit(text[index - 1])) && (index + 4 == text.Length || !char.IsDigit(text[index + 4])))
                    return year;
            }
        }
        return null;
    }

    /// <summary>Moves a shelf and switches the shelf order to manual, keeping the rest where they were.</summary>
    public void MoveRow(long profileId, IReadOnlyList<ShelfRow> rows, int from, int to)
    {
        var keys = Reordered(rows.Select(row => row.Key).ToList(), from, to);
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand("DELETE FROM shelf_rows WHERE profile_id=$profile;", connection, transaction);
        command.Parameters.AddWithValue("$profile", profileId);
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO shelf_rows(profile_id, shelf_key, position) VALUES($profile, $key, $position);";
        var key = command.Parameters.Add("$key", SqliteType.Text);
        var position = command.Parameters.Add("$position", SqliteType.Integer);
        for (int index = 0; index < keys.Count; index++)
        {
            key.Value = keys[index];
            position.Value = index;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
        var preferences = GetPreferences(profileId);
        if (preferences.RowOrder != ShelfRowOrder.Manual)
            SavePreferences(profileId, preferences with { RowOrder = ShelfRowOrder.Manual });
    }

    /// <summary>
    /// Moves a game within its shelf. The current order of every shelf becomes the manual order, so changing one shelf
    /// does not rearrange the others, and the game order switches to manual.
    /// </summary>
    public void MoveGame(long profileId, IReadOnlyList<ShelfRow> rows, string shelfKey, int from, int to)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand("DELETE FROM shelf_game_positions WHERE profile_id=$profile;", connection, transaction);
        command.Parameters.AddWithValue("$profile", profileId);
        command.ExecuteNonQuery();
        command.CommandText = "INSERT INTO shelf_game_positions(profile_id, shelf_key, game_id, position) VALUES($profile, $key, $game, $position);";
        var key = command.Parameters.Add("$key", SqliteType.Text);
        var game = command.Parameters.Add("$game", SqliteType.Integer);
        var position = command.Parameters.Add("$position", SqliteType.Integer);
        bool found = false;
        foreach (var row in rows)
        {
            var games = row.Games.Select(item => item.Id).ToList();
            if (row.Key == shelfKey)
            {
                games = Reordered(games, from, to);
                found = true;
            }
            key.Value = row.Key;
            for (int index = 0; index < games.Count; index++)
            {
                game.Value = games[index];
                position.Value = index;
                command.ExecuteNonQuery();
            }
        }
        if (!found)
            throw new ArgumentException("Unknown shelf.", nameof(shelfKey));
        transaction.Commit();
        var preferences = GetPreferences(profileId);
        if (preferences.Order != ShelfGameOrder.Manual)
            SavePreferences(profileId, preferences with { Order = ShelfGameOrder.Manual });
    }

    private static List<T> Reordered<T>(List<T> items, int from, int to)
    {
        if (from < 0 || from >= items.Count || to < 0 || to >= items.Count)
            throw new ArgumentOutOfRangeException(nameof(from));
        var item = items[from];
        items.RemoveAt(from);
        items.Insert(to, item);
        return items;
    }

    public IReadOnlyList<ShelfDecoration> Decorations(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT id, kind, media, x, y, scale, rotation FROM shelf_decorations WHERE profile_id=$profile ORDER BY id;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var items = new List<ShelfDecoration>();
        while (reader.Read())
            items.Add(new ShelfDecoration(reader.GetInt64(0), (GridWidgetKind)reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetFloat(3), reader.GetFloat(4), reader.GetFloat(5), reader.GetFloat(6)));
        return items;
    }

    /// <summary>Places a widget, or a copy of a local image or GIF, on the base.</summary>
    public long AddDecoration(long profileId, GridWidgetKind kind, string? image, float x, float y)
    {
        if (!Enum.IsDefined(kind) || (kind == GridWidgetKind.Image) != (image is not null))
            throw new ArgumentException("Invalid decoration.", nameof(kind));
        string? media = image is null ? null : _database.Packages.StoreMedia(image);
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = new SqliteCommand("SELECT count(*) FROM shelf_decorations WHERE profile_id=$profile;", connection, transaction);
        command.Parameters.AddWithValue("$profile", profileId);
        if ((long)command.ExecuteScalar()! >= DecorationLimit)
            throw new InvalidOperationException("The base is full.");
        command.CommandText = """
            INSERT INTO shelf_decorations(profile_id, kind, media, x, y, scale, rotation) VALUES($profile, $kind, $media, $x, $y, 1, 0) RETURNING id;
            """;
        command.Parameters.AddWithValue("$kind", (int)kind);
        command.Parameters.AddWithValue("$media", (object?)media ?? DBNull.Value);
        command.Parameters.AddWithValue("$x", Math.Clamp(Finite(x), 0, MaxDecorationX));
        command.Parameters.AddWithValue("$y", Math.Clamp(Finite(y), 0, 1));
        long id = (long)command.ExecuteScalar()!;
        transaction.Commit();
        return id;
    }

    /// <summary>Stores the position, scale and rotation of a decoration, clamped to the allowed ranges.</summary>
    public ShelfDecoration PlaceDecoration(long profileId, ShelfDecoration decoration)
    {
        var placed = decoration with
        {
            X = Math.Clamp(Finite(decoration.X), 0, MaxDecorationX), Y = Math.Clamp(Finite(decoration.Y), 0, 1),
            Scale = Math.Clamp(Finite(decoration.Scale, 1), 0.25f, 4), Rotation = Wrap(Finite(decoration.Rotation))
        };
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            UPDATE shelf_decorations SET x=$x, y=$y, scale=$scale, rotation=$rotation WHERE id=$id AND profile_id=$profile;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$id", decoration.Id);
        command.Parameters.AddWithValue("$x", placed.X);
        command.Parameters.AddWithValue("$y", placed.Y);
        command.Parameters.AddWithValue("$scale", placed.Scale);
        command.Parameters.AddWithValue("$rotation", placed.Rotation);
        if (command.ExecuteNonQuery() == 0)
            throw new KeyNotFoundException("The decoration does not exist.");
        return placed;
    }

    public void DeleteDecoration(long profileId, long decorationId)
    {
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("DELETE FROM shelf_decorations WHERE id=$id AND profile_id=$profile;", connection))
        {
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$id", decorationId);
            command.ExecuteNonQuery();
        }
        _database.GridMedia.PruneUnused();
    }

    private static float Finite(float value, float fallback = 0) => float.IsFinite(value) ? value : fallback;

    private static float Wrap(float degrees)
    {
        degrees %= 360;
        return degrees > 180 ? degrees - 360 : degrees < -180 ? degrees + 360 : degrees;
    }

    private Dictionary<string, long> Positions(long profileId, string sql)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var positions = new Dictionary<string, long>();
        while (reader.Read())
            positions[reader.GetString(0)] = reader.GetInt64(1);
        return positions;
    }

    private Dictionary<(string, long), long> GamePositions(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT shelf_key, game_id, position FROM shelf_game_positions WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var positions = new Dictionary<(string, long), long>();
        while (reader.Read())
            positions[(reader.GetString(0), reader.GetInt64(1))] = reader.GetInt64(2);
        return positions;
    }
}
