using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>How the games of each shelf are ordered. Manual keeps the order the user arranged.</summary>
public enum ShelfGameOrder { Title, ReleaseYear, LastPlayed, Manual }

/// <summary>How the shelves themselves are ordered: platforms then collections alphabetically, or as arranged.</summary>
public enum ShelfRowOrder { Automatic, Manual }

public enum ShelfZoom { Near, Normal, Far }

/// <summary>
/// Off keeps the chosen lighting; Day and Night fix one of them. Clock, the automatic cycle that followed the time of day,
/// was retired in R5 (the user asked for no automatic day and night cycle): a stored Clock reads as Off.
/// </summary>
public enum ShelfDayCycle { Off, Clock, Day, Night }

/// <summary>
/// Where a decoration lives: on the shelf (a sticker on its base), on the room's wall (a poster), R5, or standing on top
/// of the bookcase (a desk clock, 2026-12-17).
/// </summary>
public enum ShelfDecorationPlace { Base, Wall, Top }

/// <summary>
/// The clocks of the Shelf (instrucción del usuario, 2026-12-17): a digital alarm clock, a clock of falling cards, a small
/// screen with any digital face of the Grid, an analogue desk clock, all standing on top of the bookcase, and an analogue
/// wall clock.
/// </summary>
public enum ShelfClockModel { Alarm, Flip, Screen, Desk, Wall }

/// <summary>
/// The last game on the Shelf (instrucción del usuario, 2026-12-17): engraved on a brass plaque on the base, or its real
/// case (or the last three) standing on an acrylic stand on top of the bookcase.
/// </summary>
public enum ShelfLastGameModel { Plaque, Stand }

/// <summary>
/// The time played on the Shelf (instrucción del usuario, 2026-12-17): a brass plaque on the base; a mechanical counter, an
/// LED scoreboard or a screen with any face of the Grid on top of the bookcase; or a framed newspaper on the wall.
/// </summary>
public enum ShelfPlayTimeModel { Plaque, Counter, Scoreboard, Screen, Newspaper }

/// <summary>How the last game or the time played shows on the Shelf, and the Grid's time played options it uses.</summary>
public sealed record ShelfWidgetLook
{
    public const int MaxGames = 3;

    public ShelfLastGameModel LastGame { get; init; }
    /// <summary>How many of the last games the stand shows: 1 or <see cref="MaxGames"/>.</summary>
    public int Count { get; init; } = 1;
    public ShelfPlayTimeModel PlayTime { get; init; }
    /// <summary>The Grid's time played settings: period, format, one game or all, and the style of a screen.</summary>
    public GridPlayTime Counter { get; init; } = new();

    /// <summary>The only place where the model makes sense.</summary>
    public ShelfDecorationPlace PlaceFor(GridWidgetKind kind) => kind == GridWidgetKind.LastGame
        ? LastGame == ShelfLastGameModel.Stand ? ShelfDecorationPlace.Top : ShelfDecorationPlace.Base
        : PlayTime switch
        {
            ShelfPlayTimeModel.Plaque => ShelfDecorationPlace.Base,
            ShelfPlayTimeModel.Newspaper => ShelfDecorationPlace.Wall,
            _ => ShelfDecorationPlace.Top
        };

    /// <summary>The Grid's face as the model shows it: the counter its rolls, the scoreboard its LEDs, the newspaper its page.</summary>
    public GridPlayTime Face => PlayTime switch
    {
        ShelfPlayTimeModel.Counter => Counter with { Style = PlayTimeStyle.Mechanical },
        ShelfPlayTimeModel.Scoreboard => Counter with { Style = PlayTimeStyle.Led },
        ShelfPlayTimeModel.Newspaper => Counter with { Style = PlayTimeStyle.Newspaper },
        _ => Counter
    };

    internal static ShelfWidgetLook Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ShelfWidgetLook>(json)?.Normalized() ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    internal ShelfWidgetLook Normalized() => this with
    {
        LastGame = Enum.IsDefined(LastGame) ? LastGame : ShelfLastGameModel.Plaque,
        Count = Count >= MaxGames ? MaxGames : 1,
        PlayTime = Enum.IsDefined(PlayTime) ? PlayTime : ShelfPlayTimeModel.Plaque,
        Counter = Counter?.Normalized() ?? new()
    };

    internal string Json() => JsonSerializer.Serialize(Normalized());

    public bool Equals(ShelfWidgetLook? other) => other is not null && Json() == other.Json();

    public override int GetHashCode() => Json().GetHashCode(StringComparison.Ordinal);
}

/// <summary>A Shelf clock: its model and the Grid's digital or analogue face settings it shows.</summary>
public sealed record ShelfClock
{
    public ShelfClockModel Model { get; init; }
    public GridClock Digital { get; init; } = new();
    public GridAnalogClock Analog { get; init; } = new();

    public bool IsAnalog => Model is ShelfClockModel.Desk or ShelfClockModel.Wall;

    /// <summary>The only place where the model makes sense: a wall clock hangs on the wall, the others stand on the bookcase.</summary>
    public ShelfDecorationPlace Place => Model == ShelfClockModel.Wall ? ShelfDecorationPlace.Wall : ShelfDecorationPlace.Top;

    /// <summary>The digital face as the model shows it: an alarm clock always has LED digits and the card clock its cards.</summary>
    public GridClock Face => Model switch
    {
        ShelfClockModel.Alarm => Digital with { Style = GridClockStyle.Led },
        ShelfClockModel.Flip => Digital with { Style = GridClockStyle.Flip },
        _ => Digital
    };

    internal static ShelfClock Read(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ShelfClock>(json)?.Normalized() ?? new();
        }
        catch (JsonException)
        {
            return new();
        }
    }

    internal ShelfClock Normalized() => this with
    {
        Model = Enum.IsDefined(Model) ? Model : ShelfClockModel.Alarm,
        Digital = Digital?.Normalized() ?? new(),
        Analog = Analog?.Normalized() ?? new()
    };

    internal string Json() => JsonSerializer.Serialize(Normalized());

    /// <summary>Two clocks are equal when they store the same settings (the Grid's options are dictionaries).</summary>
    public bool Equals(ShelfClock? other) => other is not null && Json() == other.Json();

    public override int GetHashCode() => Json().GetHashCode(StringComparison.Ordinal);
}

/// <summary>
/// How an image decoration looks on the base (instrucción del usuario, 2026-12-17): plain as it was, a die-cut sticker
/// with a white edge that follows its outline, or a print framed behind glass.
/// </summary>
public enum ShelfDecorationFinish { Plain, Sticker, Framed }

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
    /// <summary>The room preset last applied (<see cref="ShelfRoomPresets"/>); the surfaces may have been changed since.</summary>
    public string Preset { get; init; } = ShelfRoomPresets.Default.Key;
    public ShelfSurface Furniture { get; init; } = ShelfRoomPresets.Default.Furniture;
    public ShelfSurface Walls { get; init; } = ShelfRoomPresets.Default.Walls;
    public ShelfSurface Floor { get; init; } = ShelfRoomPresets.Default.Floor;
    /// <summary>The rug in front of the shelf (R5).</summary>
    public ShelfSurface Rug { get; init; } = ShelfRoomPresets.Default.Rug;
    /// <summary>The wall trim: skirting, wainscot rail and cornice (R5).</summary>
    public ShelfSurface Trim { get; init; } = ShelfRoomPresets.Default.Trim;
    public float LightIntensity { get; init; } = ShelfRoomPresets.Default.LightIntensity;
    /// <summary>Colour temperature of the room light in kelvin.</summary>
    public int LightTemperature { get; init; } = ShelfRoomPresets.Default.LightTemperature;
    public bool Shadows { get; init; } = true;
    public ShelfDayCycle DayCycle { get; init; } = ShelfDayCycle.Off;

    public static ShelfPreferences Default { get; } = new();

    public IEnumerable<string> Textures => new[] { Furniture.Texture, Walls.Texture, Floor.Texture, Rug.Texture, Trim.Texture }.OfType<string>();

    /// <summary>The preferences with a room preset's surfaces and light; order, zoom and shadows stay.</summary>
    public ShelfPreferences WithPreset(ShelfRoomPreset preset) => this with
    {
        Preset = preset.Key, Furniture = preset.Furniture, Walls = preset.Walls, Floor = preset.Floor, Rug = preset.Rug, Trim = preset.Trim,
        LightIntensity = preset.LightIntensity, LightTemperature = preset.LightTemperature, DayCycle = preset.DayCycle
    };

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
            Preset = ShelfRoomPresets.Find(Preset)?.Key ?? Default.Preset,
            Furniture = Surface(Furniture, Default.Furniture), Walls = Surface(Walls, Default.Walls), Floor = Surface(Floor, Default.Floor),
            Rug = Surface(Rug, Default.Rug), Trim = Surface(Trim, Default.Trim),
            // R5: no automatic day and night cycle.
            DayCycle = DayCycle == ShelfDayCycle.Clock ? ShelfDayCycle.Off : DayCycle
        };
    }
}

/// <summary>A shelf: a platform or a collection of the profile, with its games already in the profile's order.</summary>
public sealed record ShelfRow(string Key, string Name, UserCollection? Collection, IReadOnlyList<GameEntry> Games);

/// <summary>
/// A sticker on the shelf's base or a poster on the room's wall: an image or GIF, or a widget, with free position, scale
/// and rotation. Posters came back on 2026-12-17, kept where the room's cameras can see them; the ones that hung on the
/// wall before were moved to the base by a migration that morning.
/// </summary>
/// <param name="X">Millimetres from the left end of the shelf; a poster may hang left of it, down to <see cref="ShelfStore.MinWallX"/>.</param>
/// <param name="Y">Height from 0 (bottom) to 1 (top) of the base, or of the wall for a poster; unused on top of the bookcase.</param>
/// <param name="Rotation">Degrees in the plane of the base or the wall; on top of the bookcase, the turn of the clock towards the room.</param>
/// <param name="Clock">A clock's model and face; null for every other decoration.</param>
/// <param name="Look">How the last game or the time played shows; null for every other decoration.</param>
public sealed record ShelfDecoration(long Id, GridWidgetKind Kind, string? Media, float X, float Y, float Scale, float Rotation,
    ShelfDecorationPlace Place = ShelfDecorationPlace.Base, ShelfDecorationFinish Finish = ShelfDecorationFinish.Plain, ShelfClock? Clock = null,
    ShelfWidgetLook? Look = null);

public sealed class ShelfStore
{
    public const int DecorationLimit = 200;
    public const float MaxDecorationX = 100000;
    /// <summary>A poster may hang over the television's corner, left of the shelf (R5).</summary>
    public const float MinWallX = -2000;
    private const string PlatformPrefix = "platform:";
    private const string CollectionPrefix = "collection:";
    private readonly LauncherDatabase _database;

    internal ShelfStore(LauncherDatabase database) => _database = database;

    public static string PlatformKey(string platform) => PlatformPrefix + LibraryStore.Fold(platform.Trim());
    public static string CollectionKey(long collectionId) => CollectionPrefix + collectionId.ToString(CultureInfo.InvariantCulture);

    /// <summary>The shelf colour before R5; a profile still on it never chose one and gets the new default (dark wood).</summary>
    private static readonly ShelfSurface LegacyFurniture = new("936344", ShelfMaterial.Wood), LegacyWalls = new("53483e", ShelfMaterial.Painted),
        LegacyFloor = new("5e4636", ShelfMaterial.Wood);

    public ShelfPreferences GetPreferences(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT settings FROM shelf_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteScalar() is not string json)
            return ShelfPreferences.Default;
        try
        {
            var stored = (JsonSerializer.Deserialize<ShelfPreferences>(json) ?? ShelfPreferences.Default).Validated();
            // Surfaces still on the defaults before R5 take the new room's defaults; chosen ones stay.
            return stored with
            {
                Furniture = stored.Furniture == LegacyFurniture ? ShelfPreferences.Default.Furniture : stored.Furniture,
                Walls = stored.Walls == LegacyWalls ? ShelfPreferences.Default.Walls : stored.Walls,
                Floor = stored.Floor == LegacyFloor ? ShelfPreferences.Default.Floor : stored.Floor
            };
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
        // R7: a game shows on the shelf of its display platform when it has one (a PC game among PS2 games); it still
        // runs on its real platform.
        var display = DisplayPlatforms();
        string Shown(GameEntry game) => display.TryGetValue(game.Id, out var platform) ? platform : game.Platform;
        var rows = library.GroupBy(game => PlatformKey(Shown(game)))
            .Select(group => new ShelfRow(group.Key, Shown(group.First()).Trim(), null, group.ToArray()))
            .OrderBy(row => row.Name, StringComparer.CurrentCultureIgnoreCase)
            // 2026-12-24: a collection with only a platform filter would repeat that platform's own shelf.
            .Concat(_database.UserCollections.List(profileId).Where(collection => collection.Filter is not { PlatformsOnly: true })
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
        using var command = new SqliteCommand("SELECT id, kind, media, x, y, scale, rotation, place, finish, clock, look FROM shelf_decorations WHERE profile_id=$profile ORDER BY id;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var items = new List<ShelfDecoration>();
        while (reader.Read())
            items.Add(new ShelfDecoration(reader.GetInt64(0), (GridWidgetKind)reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetFloat(3), reader.GetFloat(4), reader.GetFloat(5), reader.GetFloat(6), (ShelfDecorationPlace)reader.GetInt32(7),
                Enum.IsDefined((ShelfDecorationFinish)reader.GetInt32(8)) ? (ShelfDecorationFinish)reader.GetInt32(8) : ShelfDecorationFinish.Plain,
                reader.IsDBNull(9) ? null : ShelfClock.Read(reader.GetString(9)),
                IsWidget((GridWidgetKind)reader.GetInt32(1)) ? reader.IsDBNull(10) ? new ShelfWidgetLook() : ShelfWidgetLook.Read(reader.GetString(10)) : null));
        return items;
    }

    /// <summary>
    /// The places where a decoration makes sense (instrucción del usuario, 2026-12-17): a clock only where its model stands
    /// or hangs, an image or a widget on the base or the wall.
    /// </summary>
    public static IReadOnlyList<ShelfDecorationPlace> Places(GridWidgetKind kind, ShelfClock? clock, ShelfWidgetLook? look = null) =>
        kind == GridWidgetKind.Clock ? [(clock ?? new ShelfClock()).Place]
        : IsWidget(kind) ? [(look ?? new ShelfWidgetLook()).PlaceFor(kind)]
        : [ShelfDecorationPlace.Base, ShelfDecorationPlace.Wall];

    /// <summary>The last game and the time played: widgets with a <see cref="ShelfWidgetLook"/>.</summary>
    public static bool IsWidget(GridWidgetKind kind) => kind is GridWidgetKind.LastGame or GridWidgetKind.PlayTime;

    /// <summary>Places a widget, or a copy of a local image or GIF, on the base.</summary>
    public long AddDecoration(long profileId, GridWidgetKind kind, string? image, float x, float y) =>
        AddStoredDecoration(profileId, kind, image is null ? null : _database.Packages.StoreMedia(image), x, y);

    /// <summary>
    /// Places a widget, or an image already in managed storage (<see cref="GridMedia"/> or a package widget), on the base
    /// with its finish and scale.
    /// </summary>
    /// <remarks>A clock goes where its model makes sense, whatever <paramref name="place"/> says.</remarks>
    public long AddStoredDecoration(long profileId, GridWidgetKind kind, string? media, float x, float y,
        ShelfDecorationFinish finish = ShelfDecorationFinish.Plain, float scale = 1, ShelfDecorationPlace place = ShelfDecorationPlace.Base,
        ShelfClock? clock = null, ShelfWidgetLook? look = null)
    {
        clock = kind == GridWidgetKind.Clock ? (clock ?? new()).Normalized() : null;
        look = IsWidget(kind) ? (look ?? new()).Normalized() : null;
        if (clock is not null)
            place = clock.Place;
        if (look is not null)
            place = look.PlaceFor(kind);
        if (!Places(kind, clock, look).Contains(place))
            throw new ArgumentException("Invalid place.", nameof(place));
        if (!Enum.IsDefined(kind) || kind == GridWidgetKind.AnalogClock || (kind == GridWidgetKind.Image) != (media is not null))
            throw new ArgumentException("Invalid decoration.", nameof(kind));
        if (!Enum.IsDefined(finish))
            throw new ArgumentException("Invalid finish.", nameof(finish));
        RequireStored(media);
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = new SqliteCommand("SELECT count(*) FROM shelf_decorations WHERE profile_id=$profile;", connection, transaction);
        command.Parameters.AddWithValue("$profile", profileId);
        if ((long)command.ExecuteScalar()! >= DecorationLimit)
            throw new InvalidOperationException("The base is full.");
        command.CommandText = """
            INSERT INTO shelf_decorations(profile_id, kind, media, x, y, scale, rotation, place, finish, clock, look)
            VALUES($profile, $kind, $media, $x, $y, $scale, 0, $place, $finish, $clock, $look) RETURNING id;
            """;
        command.Parameters.AddWithValue("$kind", (int)kind);
        command.Parameters.AddWithValue("$media", (object?)media ?? DBNull.Value);
        command.Parameters.AddWithValue("$x", Math.Clamp(Finite(x), MinX(place), MaxDecorationX));
        command.Parameters.AddWithValue("$y", Math.Clamp(Finite(y), 0, 1));
        command.Parameters.AddWithValue("$scale", ClampScale(scale));
        command.Parameters.AddWithValue("$place", (int)place);
        command.Parameters.AddWithValue("$finish", kind == GridWidgetKind.Image ? (int)finish : (int)ShelfDecorationFinish.Plain);
        command.Parameters.AddWithValue("$clock", (object?)clock?.Json() ?? DBNull.Value);
        command.Parameters.AddWithValue("$look", (object?)look?.Json() ?? DBNull.Value);
        long id = (long)command.ExecuteScalar()!;
        transaction.Commit();
        return id;
    }

    /// <summary>
    /// Changes what a decoration shows and how (2026-12-17): its image (null keeps it), its finish and its scale. A widget
    /// keeps its kind and has no finish. The image it no longer uses is removed from managed storage. A clock takes
    /// <paramref name="clock"/> (null keeps it); a new model that belongs elsewhere moves it there.
    /// </summary>
    public ShelfDecoration UpdateDecoration(long profileId, long decorationId, string? media, ShelfDecorationFinish finish, float scale,
        ShelfClock? clock = null, ShelfWidgetLook? look = null)
    {
        if (!Enum.IsDefined(finish))
            throw new ArgumentException("Invalid finish.", nameof(finish));
        var current = Decorations(profileId).FirstOrDefault(item => item.Id == decorationId)
            ?? throw new KeyNotFoundException("The decoration does not exist.");
        if (media is not null && current.Kind != GridWidgetKind.Image)
            throw new ArgumentException("Only an image decoration has an image.", nameof(media));
        if (clock is not null && current.Kind != GridWidgetKind.Clock)
            throw new ArgumentException("Only a clock has clock settings.", nameof(clock));
        if (look is not null && !IsWidget(current.Kind))
            throw new ArgumentException("Only the last game and the time played have a look.", nameof(look));
        RequireStored(media);
        var updated = current with
        {
            Media = media ?? current.Media, Scale = ClampScale(scale),
            Finish = current.Kind == GridWidgetKind.Image ? finish : ShelfDecorationFinish.Plain,
            Clock = clock?.Normalized() ?? current.Clock,
            Look = look?.Normalized() ?? current.Look
        };
        var belongs = Places(updated.Kind, updated.Clock, updated.Look)[0];
        if (current.Kind != GridWidgetKind.Image && belongs != current.Place)
            updated = updated with { Place = belongs, X = Math.Max(0, updated.X), Y = 0.5f, Rotation = 0 };
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("""
            UPDATE shelf_decorations SET media=$media, scale=$scale, finish=$finish, clock=$clock, look=$look, place=$place, x=$x, y=$y, rotation=$rotation
            WHERE id=$id AND profile_id=$profile;
            """, connection))
        {
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$id", decorationId);
            command.Parameters.AddWithValue("$media", (object?)updated.Media ?? DBNull.Value);
            command.Parameters.AddWithValue("$scale", updated.Scale);
            command.Parameters.AddWithValue("$finish", (int)updated.Finish);
            command.Parameters.AddWithValue("$clock", (object?)updated.Clock?.Json() ?? DBNull.Value);
            command.Parameters.AddWithValue("$look", (object?)updated.Look?.Json() ?? DBNull.Value);
            command.Parameters.AddWithValue("$place", (int)updated.Place);
            command.Parameters.AddWithValue("$x", updated.X);
            command.Parameters.AddWithValue("$y", updated.Y);
            command.Parameters.AddWithValue("$rotation", updated.Rotation);
            command.ExecuteNonQuery();
        }
        if (updated.Media != current.Media)
            _database.GridMedia.PruneUnused();
        return updated;
    }

    private void RequireStored(string? media)
    {
        if (media is not null && !media.StartsWith(PackageStore.MediaPrefix, StringComparison.Ordinal) && _database.GridMedia.PathOf(media) is null)
            throw new FileNotFoundException("The image is not in managed storage.", media);
    }

    private static float ClampScale(float scale) => Math.Clamp(Finite(scale, 1), 0.25f, 4);

    /// <summary>
    /// Stores the place (base or wall), position, scale and rotation of a decoration, clamped to the allowed ranges. The
    /// Shelf keeps a poster where the room's cameras can see it (2026-12-17).
    /// </summary>
    /// <remarks>A clock keeps its place (a place where it makes no sense is refused); its settings are not changed here.</remarks>
    public ShelfDecoration PlaceDecoration(long profileId, ShelfDecoration decoration)
    {
        if (!Places(decoration.Kind, decoration.Clock, decoration.Look).Contains(decoration.Place))
            throw new ArgumentException("A decoration of this kind does not go there.", nameof(decoration));
        var placed = decoration with
        {
            X = Math.Clamp(Finite(decoration.X), MinX(decoration.Place), MaxDecorationX), Y = Math.Clamp(Finite(decoration.Y), 0, 1),
            Scale = ClampScale(decoration.Scale), Rotation = Wrap(Finite(decoration.Rotation))
        };
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            UPDATE shelf_decorations SET x=$x, y=$y, scale=$scale, rotation=$rotation, place=$place WHERE id=$id AND profile_id=$profile;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$id", decoration.Id);
        command.Parameters.AddWithValue("$x", placed.X);
        command.Parameters.AddWithValue("$y", placed.Y);
        command.Parameters.AddWithValue("$scale", placed.Scale);
        command.Parameters.AddWithValue("$rotation", placed.Rotation);
        command.Parameters.AddWithValue("$place", Enum.IsDefined(placed.Place) ? (int)placed.Place : throw new ArgumentException("Invalid place.", nameof(decoration)));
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

    private static float MinX(ShelfDecorationPlace place) => place == ShelfDecorationPlace.Wall ? MinWallX : 0;

    /// <summary>
    /// The platforms whose shelves show games apart from where they run (R7), by game. Only presentation: the platform,
    /// store and launch of the game never change.
    /// </summary>
    public IReadOnlyDictionary<long, string> DisplayPlatforms()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id, platform FROM game_display_platforms;", connection);
        using var reader = command.ExecuteReader();
        var platforms = new Dictionary<long, string>();
        while (reader.Read())
            platforms[reader.GetInt64(0)] = reader.GetString(1);
        return platforms;
    }

    public string? DisplayPlatform(long gameId) => DisplayPlatforms().GetValueOrDefault(gameId);

    /// <summary>Shows a game on another platform's shelf, or back on its own with null (or its own platform).</summary>
    public void SetDisplayPlatform(long gameId, string? platform)
    {
        platform = platform?.Trim();
        if (platform is { Length: > 120 })
            throw new ArgumentException("Platform name too long.", nameof(platform));
        using var connection = _database.Open();
        using (var game = new SqliteCommand("SELECT platform FROM games WHERE id=$game;", connection))
        {
            game.Parameters.AddWithValue("$game", gameId);
            if (game.ExecuteScalar() is not string own)
                throw new ArgumentException("Unknown game.", nameof(gameId));
            if (platform is { Length: 0 } || (platform is not null && LibraryStore.Fold(platform) == LibraryStore.Fold(own)))
                platform = null;
        }
        using var command = new SqliteCommand(platform is null
            ? "DELETE FROM game_display_platforms WHERE game_id=$game;"
            : "INSERT INTO game_display_platforms(game_id, platform) VALUES($game, $platform) ON CONFLICT(game_id) DO UPDATE SET platform=excluded.platform;",
            connection);
        command.Parameters.AddWithValue("$game", gameId);
        if (platform is not null)
            command.Parameters.AddWithValue("$platform", platform);
        command.ExecuteNonQuery();
    }

    /// <summary>The logo shown on a shelf's plaque (R5): a managed image per shelf key, shared by every profile.</summary>
    public string? Logo(string shelfKey)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT media FROM shelf_logos WHERE shelf_key=$key;", connection);
        command.Parameters.AddWithValue("$key", shelfKey);
        return command.ExecuteScalar() as string is { } media && _database.GridMedia.PathOf(media) is not null ? media : null;
    }

    /// <summary>Every shelf key with a logo, for drawing all plaques without one query each.</summary>
    public IReadOnlyDictionary<string, string> Logos()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT shelf_key, media FROM shelf_logos;", connection);
        using var reader = command.ExecuteReader();
        var logos = new Dictionary<string, string>(StringComparer.Ordinal);
        while (reader.Read())
            logos[reader.GetString(0)] = reader.GetString(1);
        return logos;
    }

    /// <summary>Stores a copy of a local image as the shelf's logo, or removes it with null.</summary>
    public void SetLogo(string shelfKey, string? image)
    {
        if (string.IsNullOrWhiteSpace(shelfKey) || shelfKey.Length > 300)
            throw new ArgumentException("Invalid shelf.", nameof(shelfKey));
        string? media = image is null ? null : _database.GridMedia.Import(image);
        using (var connection = _database.Open())
        using (var command = new SqliteCommand(media is null
            ? "DELETE FROM shelf_logos WHERE shelf_key=$key;"
            : "INSERT INTO shelf_logos(shelf_key, media) VALUES($key, $media) ON CONFLICT(shelf_key) DO UPDATE SET media=excluded.media;", connection))
        {
            command.Parameters.AddWithValue("$key", shelfKey);
            if (media is not null)
                command.Parameters.AddWithValue("$media", media);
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
