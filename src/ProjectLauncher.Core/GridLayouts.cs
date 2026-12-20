using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>A Grid folder. Manual folders hold the games put in them; automatic ones show what their filter matches.</summary>
public sealed record GridFolder(long Id, string Name, GameFilter? Filter, GridFolderOpen Open = GridFolderOpen.Window,
    GridFolderLook Look = GridFolderLook.Thumbnails, string? Image = null, string? Platform = null)
{
    public bool Automatic => Filter is not null;
    public bool FullScreen => Open == GridFolderOpen.FullScreen;
}

/// <summary>Grid widgets. Application and music widgets are shortcuts: their target names what they open.</summary>
/// <remarks>RandomGame (2026-12-16) shuffles the artwork of the Grid's games and stops on one at random.</remarks>
public enum GridWidgetKind { Clock = 1, LastGame = 2, PlayTime = 3, Image = 4, App = 5, Music = 6, AnalogClock = 7, RandomGame = 8 }

/// <summary>
/// A Grid widget, <paramref name="Width"/> × <paramref name="Height"/> cells. Image widgets show a managed copy of a local
/// image or GIF; application widgets target «app:id» and music widgets «album:id», «track:id», «playlist:id»,
/// «music:favorites» or «music:downloaded» (the automatic playlists).
/// </summary>
public sealed record GridWidget(long Id, GridWidgetKind Kind, string? Media, int Width = 1, int Height = 1, string? Target = null,
    GridClock? Clock = null, GridAnalogClock? AnalogClock = null, GridPlayTime? PlayTime = null, GridWidgetLook? Look = null)
{
    /// <summary>The sizes each kind can take, from the smallest.</summary>
    public static IReadOnlyList<(int Width, int Height)> Sizes(GridWidgetKind kind) => kind switch
    {
        GridWidgetKind.Image => [(1, 1), (2, 1), (2, 2), (3, 2)],
        _ => [(1, 1), (2, 1)]
    };

    /// <summary>A stored size its kind no longer allows (2 × 2 before 2026-12-20) becomes the largest allowed one that fits.</summary>
    public static (int Width, int Height) Fit(GridWidgetKind kind, int width, int height)
    {
        var sizes = Sizes(kind);
        if (sizes.Contains((width, height)))
            return (width, height);
        return sizes.Where(size => size.Width <= width && size.Height <= height).DefaultIfEmpty(sizes[0]).Last();
    }

    public long? TargetId(string prefix) => Target is { } target && target.StartsWith(prefix + ":", StringComparison.Ordinal)
        && long.TryParse(target.AsSpan(prefix.Length + 1), out long id) ? id : null;
}

/// <summary>What a Grid cell holds: a game, a folder or a widget.</summary>
public sealed record GridItem(GameEntry? Game, GridFolder? Folder, GridWidget? Widget = null)
{
    public static GridItem Of(GameEntry game) => new(game, null);
    public static GridItem Of(GridFolder folder) => new(null, folder);
    public static GridItem Of(GridWidget widget) => new(null, null, widget);
    public string Title => Game?.Title ?? Folder?.Name ?? Widget!.Kind.ToString();
}

public sealed class InvalidGridFolderException(string field) : ArgumentException($"Invalid folder {field}.", field);

/// <summary>
/// The free Grid layout of each profile: cells keep the slot the user gave them and gaps stay where they were left.
/// Items without a slot follow the last placed one, so new games never fill a gap. Games inside a manual folder
/// leave the main layout; automatic folders are views and move nothing.
/// </summary>
public sealed class GridLayouts
{
    public const int SlotLimit = 999_999;
    public const int FolderNameLimit = 80;
    private readonly LauncherDatabase _database;

    internal GridLayouts(LauncherDatabase database) => _database = database;

    public bool IsCustom(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT EXISTS(SELECT 1 FROM grid_cells WHERE profile_id=$profile);", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        return (long)command.ExecuteScalar()! == 1;
    }

    /// <summary>Places games and folders in their saved slots. Null entries are gaps; there are no trailing gaps.</summary>
    public IReadOnlyList<GridItem?> Arrange(long profileId, IReadOnlyList<GameEntry> games)
    {
        var folders = Folders(profileId);
        var widgets = Widgets(profileId);
        var byWidget = widgets.ToDictionary(widget => widget.Id);
        var filed = FiledGames(profileId);
        var byGame = games.Where(game => !filed.Contains(game.Id)).ToDictionary(game => game.Id);
        var byFolder = folders.ToDictionary(folder => folder.Id);
        var slots = new SortedDictionary<int, GridItem>();
        foreach (var (slot, game, folder, widget) in ReadSlots(profileId))
        {
            if (game is { } gameId && byGame.TryGetValue(gameId, out var entry))
                slots[slot] = GridItem.Of(entry);
            else if (folder is { } folderId && byFolder.TryGetValue(folderId, out var item))
                slots[slot] = GridItem.Of(item);
            else if (widget is { } widgetId && byWidget.TryGetValue(widgetId, out var cell))
                slots[slot] = GridItem.Of(cell);
        }
        int next = slots.Count == 0 ? 0 : slots.Keys.Max() + 1;
        var placedGames = slots.Values.Where(item => item.Game is not null).Select(item => item.Game!.Id).ToHashSet();
        var placedFolders = slots.Values.Where(item => item.Folder is not null).Select(item => item.Folder!.Id).ToHashSet();
        var placedWidgets = slots.Values.Where(item => item.Widget is not null).Select(item => item.Widget!.Id).ToHashSet();
        foreach (var folder in folders.Where(folder => !placedFolders.Contains(folder.Id)))
            slots[next++] = GridItem.Of(folder);
        foreach (var widget in widgets.Where(widget => !placedWidgets.Contains(widget.Id)))
            slots[next++] = GridItem.Of(widget);
        foreach (var game in games.Where(game => byGame.ContainsKey(game.Id) && !placedGames.Contains(game.Id)))
            slots[next++] = GridItem.Of(game);
        var result = new GridItem?[slots.Count == 0 ? 0 : slots.Keys.Max() + 1];
        foreach (var (slot, item) in slots)
            result[slot] = item;
        return result;
    }

    /// <summary>Moves a cell to another slot. An occupied target swaps both cells.</summary>
    public void Move(long profileId, IReadOnlyList<GridItem?> arrangement, int from, int to)
    {
        if (from < 0 || from >= arrangement.Count || arrangement[from] is null)
            throw new ArgumentOutOfRangeException(nameof(from));
        if (to is < 0 or > SlotLimit)
            throw new ArgumentOutOfRangeException(nameof(to));
        var slots = ToList(arrangement, Math.Max(arrangement.Count, to + 1));
        (slots[from], slots[to]) = (slots[to], slots[from]);
        Save(profileId, slots);
    }

    /// <summary>Opens a gap at a slot, pushing that slot and the following ones forward.</summary>
    public void InsertGap(long profileId, IReadOnlyList<GridItem?> arrangement, int slot)
    {
        if (slot < 0 || slot >= arrangement.Count)
            throw new ArgumentOutOfRangeException(nameof(slot));
        if (arrangement.Count >= SlotLimit)
            throw new InvalidOperationException("The layout is full.");
        var slots = ToList(arrangement, arrangement.Count);
        slots.Insert(slot, null);
        Save(profileId, slots);
    }

    /// <summary>Closes a gap, pulling the following slots back.</summary>
    public void RemoveGap(long profileId, IReadOnlyList<GridItem?> arrangement, int slot)
    {
        if (slot < 0 || slot >= arrangement.Count || arrangement[slot] is not null)
            throw new ArgumentOutOfRangeException(nameof(slot));
        var slots = ToList(arrangement, arrangement.Count);
        slots.RemoveAt(slot);
        Save(profileId, slots);
    }

    /// <summary>Forgets the custom positions so the Grid returns to its default order. Folders and their games are kept.</summary>
    public void Reset(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM grid_cells WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.ExecuteNonQuery();
    }

    public IReadOnlyList<GridFolder> Folders(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT id, name, filter, full_screen, open_mode, look, image, platform FROM grid_folders WHERE profile_id=$profile ORDER BY id;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var folders = new List<GridFolder>();
        while (reader.Read())
        {
            GameFilter? filter = null;
            if (!reader.IsDBNull(2))
            {
                try { filter = GameFilter.FromJson(reader.GetString(2)); }
                catch (Exception error) when (error is JsonException or ArgumentException) { filter = GameFilter.All; }
            }
            var open = reader.IsDBNull(4) ? reader.GetBoolean(3) ? GridFolderOpen.FullScreen : GridFolderOpen.Window : (GridFolderOpen)reader.GetInt32(4);
            folders.Add(new GridFolder(reader.GetInt64(0), reader.GetString(1), filter, open, (GridFolderLook)reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6), reader.IsDBNull(7) ? null : reader.GetString(7)));
        }
        return folders;
    }

    /// <summary>
    /// Creates a folder. With an arrangement it is placed at <paramref name="slot"/> when that cell is free and
    /// otherwise after the last cell; without one it is shown before the games without a position.
    /// </summary>
    public long CreateFolder(long profileId, string name, GameFilter? filter, GridFolderOpen open,
        IReadOnlyList<GridItem?>? arrangement = null, int? slot = null)
    {
        name = ValidateName(name);
        filter = filter?.Normalize();
        long id;
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("""
            INSERT INTO grid_folders(profile_id, name, automatic, filter, full_screen, open_mode) VALUES($profile, $name, $automatic, $filter, $full, $open)
            RETURNING id;
            """, connection))
        {
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$automatic", filter is not null);
            command.Parameters.AddWithValue("$filter", (object?)filter?.ToJson() ?? DBNull.Value);
            command.Parameters.AddWithValue("$full", open == GridFolderOpen.FullScreen);
            command.Parameters.AddWithValue("$open", (int)open);
            id = (long)command.ExecuteScalar()!;
        }
        if (arrangement is not null)
        {
            int at = slot is int wanted && wanted is >= 0 and <= SlotLimit && (wanted >= arrangement.Count || arrangement[wanted] is null)
                ? wanted : arrangement.Count;
            var slots = ToList(arrangement, Math.Max(arrangement.Count, at + 1));
            for (int index = 0; index < slots.Count; index++)
                if (slots[index]?.Folder == id)
                    slots[index] = null;
            slots[at] = (null, id, null);
            Save(profileId, slots);
        }
        return id;
    }

    public void UpdateFolder(long profileId, long folderId, string name, GameFilter? filter, GridFolderOpen open)
    {
        if (!Enum.IsDefined(open))
            throw new InvalidGridFolderException("open");
        name = ValidateName(name);
        filter = filter?.Normalize();
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var command = new SqliteCommand("""
            UPDATE grid_folders SET name=$name, automatic=$automatic, filter=$filter, full_screen=$full, open_mode=$open
            WHERE id=$id AND profile_id=$profile;
            """, connection, transaction))
        {
            command.Parameters.AddWithValue("$id", folderId);
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$name", name);
            command.Parameters.AddWithValue("$automatic", filter is not null);
            command.Parameters.AddWithValue("$filter", (object?)filter?.ToJson() ?? DBNull.Value);
            command.Parameters.AddWithValue("$full", open == GridFolderOpen.FullScreen);
            command.Parameters.AddWithValue("$open", (int)open);
            if (command.ExecuteNonQuery() != 1)
                throw new KeyNotFoundException();
        }
        if (filter is not null)
        {
            // An automatic folder holds no games of its own: they return to the main layout.
            using var release = new SqliteCommand("DELETE FROM grid_folder_games WHERE folder_id=$id;", connection, transaction);
            release.Parameters.AddWithValue("$id", folderId);
            release.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>
    /// Sets how a folder cell looks. A custom image takes a managed copy of <paramref name="image"/>; the console look uses
    /// <paramref name="platform"/> for its colour and label.
    /// </summary>
    public void SetFolderLook(long profileId, long folderId, GridFolderLook look, string? image = null, string? platform = null)
    {
        if (!Enum.IsDefined(look) || (look == GridFolderLook.Image && image is null))
            throw new InvalidGridFolderException("look");
        string? media = look == GridFolderLook.Image ? GridColors.IsMediaName(image) && _database.GridMedia.PathOf(image!) is not null
            ? image : _database.GridMedia.Import(image!) : null;
        platform = look == GridFolderLook.Platform ? (platform ?? "").Trim() : null;
        if (platform is { Length: > 80 })
            throw new InvalidGridFolderException("platform");
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("UPDATE grid_folders SET look=$look, image=$image, platform=$platform WHERE id=$id AND profile_id=$profile;",
            connection))
        {
            command.Parameters.AddWithValue("$id", folderId);
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$look", (int)look);
            command.Parameters.AddWithValue("$image", (object?)media ?? DBNull.Value);
            command.Parameters.AddWithValue("$platform", (object?)platform ?? DBNull.Value);
            if (command.ExecuteNonQuery() != 1)
                throw new KeyNotFoundException();
        }
        _database.GridMedia.PruneUnused();
    }

    /// <summary>
    /// Since 2026-12-15 every folder is manual: an automatic folder keeps the games its filter matches now (those not
    /// already in another folder) and stops following the filter. Returns how many folders changed.
    /// </summary>
    public int ConvertAutomaticFolders(long profileId)
    {
        var automatic = Folders(profileId).Where(folder => folder.Automatic).ToArray();
        if (automatic.Length == 0)
            return 0;
        var contents = automatic.ToDictionary(folder => folder.Id, folder => FolderGames(profileId, folder).Select(game => game.Id).ToArray());
        var filed = FiledGames(profileId);
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        foreach (var folder in automatic)
        {
            using (var update = new SqliteCommand("UPDATE grid_folders SET automatic=0, filter=NULL WHERE id=$id AND profile_id=$profile;", connection, transaction))
            {
                update.Parameters.AddWithValue("$id", folder.Id);
                update.Parameters.AddWithValue("$profile", profileId);
                update.ExecuteNonQuery();
            }
            int position = 0;
            foreach (long game in contents[folder.Id].Where(filed.Add))
            {
                using var insert = new SqliteCommand("""
                    DELETE FROM grid_cells WHERE profile_id=$profile AND game_id=$game;
                    INSERT INTO grid_folder_games(folder_id, game_id, position) VALUES($folder, $game, $position);
                    """, connection, transaction);
                insert.Parameters.AddWithValue("$profile", profileId);
                insert.Parameters.AddWithValue("$folder", folder.Id);
                insert.Parameters.AddWithValue("$game", game);
                insert.Parameters.AddWithValue("$position", position++);
                insert.ExecuteNonQuery();
            }
        }
        transaction.Commit();
        return automatic.Length;
    }

    /// <summary>Deletes a folder. The games of a manual folder return to the main layout after the last cell.</summary>
    public void DeleteFolder(long profileId, long folderId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM grid_folders WHERE id=$id AND profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$id", folderId);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
        _database.GridMedia.PruneUnused();
    }

    /// <summary>Puts a game in a manual folder, taking it out of the main layout and of any other folder of the profile.</summary>
    public void AddToFolder(long profileId, long folderId, long gameId)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var check = new SqliteCommand("SELECT automatic FROM grid_folders WHERE id=$id AND profile_id=$profile;", connection, transaction))
        {
            check.Parameters.AddWithValue("$id", folderId);
            check.Parameters.AddWithValue("$profile", profileId);
            if (check.ExecuteScalar() is not long automatic)
                throw new KeyNotFoundException();
            if (automatic == 1)
                throw new InvalidGridFolderException("automatic");
        }
        using (var command = new SqliteCommand("""
            DELETE FROM grid_folder_games WHERE game_id=$game AND folder_id IN (SELECT id FROM grid_folders WHERE profile_id=$profile);
            DELETE FROM grid_cells WHERE profile_id=$profile AND game_id=$game;
            INSERT INTO grid_folder_games(folder_id, game_id, position)
            VALUES($folder, $game, (SELECT coalesce(max(position), -1) + 1 FROM grid_folder_games WHERE folder_id=$folder));
            """, connection, transaction))
        {
            command.Parameters.AddWithValue("$folder", folderId);
            command.Parameters.AddWithValue("$game", gameId);
            command.Parameters.AddWithValue("$profile", profileId);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>Takes a game out of a manual folder; it returns to the main layout after the last cell.</summary>
    public void RemoveFromFolder(long folderId, long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM grid_folder_games WHERE folder_id=$folder AND game_id=$game;", connection);
        command.Parameters.AddWithValue("$folder", folderId);
        command.Parameters.AddWithValue("$game", gameId);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
    }

    /// <summary>Removes a game from the profile's folder and inserts it before the saved cells, keeping their gaps.</summary>
    public bool TryRemoveFromFolderToFront(long profileId, long folderId, long gameId)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var command = new SqliteCommand("""
            DELETE FROM grid_folder_games WHERE folder_id=$folder AND game_id=$game
                AND EXISTS (SELECT 1 FROM grid_folders WHERE id=$folder AND profile_id=$profile AND automatic=0);
            """, connection, transaction);
        command.Parameters.AddWithValue("$folder", folderId);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteNonQuery() != 1)
            return false;

        command.CommandText = "DELETE FROM grid_cells WHERE profile_id=$profile AND game_id=$game;";
        command.ExecuteNonQuery();
        command.CommandText = "SELECT slot FROM grid_cells WHERE profile_id=$profile ORDER BY slot DESC;";
        var slots = new List<int>();
        using (var reader = command.ExecuteReader())
            while (reader.Read())
                slots.Add(reader.GetInt32(0));
        if (slots.Count > 0 && slots[0] >= SlotLimit)
            return false;

        // Move from the end so a row never collides with the unique slot of the next row.
        command.CommandText = "UPDATE grid_cells SET slot=slot+1 WHERE profile_id=$profile AND slot=$slot;";
        var slot = command.Parameters.Add("$slot", SqliteType.Integer);
        foreach (int from in slots)
        {
            slot.Value = from;
            command.ExecuteNonQuery();
        }
        command.CommandText = "INSERT INTO grid_cells(profile_id, slot, game_id) VALUES($profile, 0, $game);";
        command.ExecuteNonQuery();
        transaction.Commit();
        return true;
    }

    /// <summary>The games a folder shows: the ones put in it, or the ones its filter matches.</summary>
    public IReadOnlyList<GameEntry> FolderGames(long profileId, GridFolder folder)
    {
        if (folder.Filter is { } filter)
            return _database.Collections.List(profileId, filter);
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id FROM grid_folder_games WHERE folder_id=$folder ORDER BY position, game_id;", connection);
        command.Parameters.AddWithValue("$folder", folder.Id);
        var order = new List<long>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                order.Add(reader.GetInt64(0));
        }
        var games = _database.Library.ListAll(profileId).ToDictionary(game => game.Id);
        return order.Where(games.ContainsKey).Select(id => games[id]).ToArray();
    }

    private static string ValidateName(string name)
    {
        name = name.Trim();
        if (name.Length is < 1 or > FolderNameLimit || name.Any(char.IsControl))
            throw new InvalidGridFolderException("name");
        return name;
    }

    private static List<(long? Game, long? Folder, long? Widget)?> ToList(IReadOnlyList<GridItem?> arrangement, int length)
    {
        var slots = arrangement.Select(item => item is null ? null
            : ((long? Game, long? Folder, long? Widget)?)(item.Game?.Id, item.Folder?.Id, item.Widget?.Id)).ToList();
        while (slots.Count < length)
            slots.Add(null);
        return slots;
    }

    private void Save(long profileId, IReadOnlyList<(long? Game, long? Folder, long? Widget)?> slots)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var clear = new SqliteCommand("DELETE FROM grid_cells WHERE profile_id=$profile;", connection, transaction))
        {
            clear.Parameters.AddWithValue("$profile", profileId);
            clear.ExecuteNonQuery();
        }
        using var insert = new SqliteCommand("INSERT INTO grid_cells(profile_id, slot, game_id, folder_id, widget_id) VALUES($profile, $slot, $game, $folder, $widget);",
            connection, transaction);
        insert.Parameters.AddWithValue("$profile", profileId);
        var slotParameter = insert.Parameters.Add("$slot", SqliteType.Integer);
        var game = insert.Parameters.Add("$game", SqliteType.Integer);
        var folder = insert.Parameters.Add("$folder", SqliteType.Integer);
        var widget = insert.Parameters.Add("$widget", SqliteType.Integer);
        for (int slot = 0; slot < slots.Count; slot++)
        {
            if (slots[slot] is not { } cell)
                continue;
            slotParameter.Value = slot;
            game.Value = (object?)cell.Game ?? DBNull.Value;
            folder.Value = (object?)cell.Folder ?? DBNull.Value;
            widget.Value = (object?)cell.Widget ?? DBNull.Value;
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    private HashSet<long> FiledGames(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT f.game_id FROM grid_folder_games f JOIN grid_folders g ON g.id=f.folder_id WHERE g.profile_id=$profile;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var games = new HashSet<long>();
        while (reader.Read())
            games.Add(reader.GetInt64(0));
        return games;
    }

    private List<(int Slot, long? Game, long? Folder, long? Widget)> ReadSlots(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT slot, game_id, folder_id, widget_id FROM grid_cells WHERE profile_id=$profile ORDER BY slot;",
            connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var slots = new List<(int, long?, long?, long?)>();
        while (reader.Read())
            slots.Add((reader.GetInt32(0), reader.IsDBNull(1) ? null : reader.GetInt64(1), reader.IsDBNull(2) ? null : reader.GetInt64(2),
                reader.IsDBNull(3) ? null : reader.GetInt64(3)));
        return slots;
    }

    public IReadOnlyList<GridWidget> Widgets(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT id, kind, media, width, height, target, clock, analog_clock, play_time, look FROM grid_widgets WHERE profile_id=$profile ORDER BY id;",
            connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var widgets = new List<GridWidget>();
        while (reader.Read())
        {
            var kind = (GridWidgetKind)reader.GetInt32(1);
            var (width, height) = GridWidget.Fit(kind, reader.GetInt32(3), reader.GetInt32(4));
            widgets.Add(new GridWidget(reader.GetInt64(0), kind, reader.IsDBNull(2) ? null : reader.GetString(2),
                width, height, reader.IsDBNull(5) ? null : reader.GetString(5),
                reader.IsDBNull(6) ? null : GridClock.Read(reader.GetString(6)),
                reader.IsDBNull(7) ? null : GridAnalogClock.Read(reader.GetString(7)),
                reader.IsDBNull(8) ? null : GridPlayTime.Read(reader.GetString(8)),
                reader.IsDBNull(9) ? null : GridWidgetLook.Read(reader.GetString(9), kind)));
        }
        return widgets;
    }

    /// <summary>
    /// Adds a widget. An image widget takes a managed copy of <paramref name="image"/>. With an arrangement and a free
    /// slot it is placed there; otherwise it goes after the last cell.
    /// </summary>
    public long CreateWidget(long profileId, GridWidgetKind kind, string? image = null,
        IReadOnlyList<GridItem?>? arrangement = null, int? slot = null, string? target = null, GridClock? clock = null,
        GridAnalogClock? analog = null, GridPlayTime? playTime = null, GridWidgetLook? look = null)
    {
        if (!Enum.IsDefined(kind) || (kind == GridWidgetKind.Image) != (image is not null)
            || (kind is GridWidgetKind.App or GridWidgetKind.Music) != (target is not null) || target is { Length: > 100 }
            || clock is not null && kind != GridWidgetKind.Clock || analog is not null && kind != GridWidgetKind.AnalogClock
            || playTime is not null && kind != GridWidgetKind.PlayTime || look is not null && !GridWidgetLook.Supports(kind))
            throw new ArgumentException("Invalid widget.", nameof(kind));
        string? media = image is null ? null : StoreWidgetMedia(image);
        long id;
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("INSERT INTO grid_widgets(profile_id, kind, media, target, clock, analog_clock, play_time, look) VALUES($profile, $kind, $media, $target, $clock, $analog, $play, $look) RETURNING id;",
            connection))
        {
            command.Parameters.AddWithValue("$target", (object?)target ?? DBNull.Value);
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$kind", (int)kind);
            command.Parameters.AddWithValue("$media", (object?)media ?? DBNull.Value);
            command.Parameters.AddWithValue("$clock", ClockValue(clock));
            command.Parameters.AddWithValue("$analog", AnalogValue(analog));
            command.Parameters.AddWithValue("$play", PlayTimeValue(playTime));
            command.Parameters.AddWithValue("$look", LookValue(look, kind));
            id = (long)command.ExecuteScalar()!;
        }
        if (arrangement is not null)
        {
            int at = slot is int wanted && wanted is >= 0 and <= SlotLimit && (wanted >= arrangement.Count || arrangement[wanted] is null)
                ? wanted : arrangement.Count;
            var slots = ToList(arrangement, Math.Max(arrangement.Count, at + 1));
            // A layout read before a widget was deleted may still name its id, which SQLite can give to the new one.
            for (int index = 0; index < slots.Count; index++)
                if (slots[index]?.Widget == id)
                    slots[index] = null;
            slots[at] = (null, null, id);
            Save(profileId, slots);
        }
        return id;
    }

    /// <summary>
    /// Changes what a widget shows (the widget editor, 2026-12-15): the target of a shortcut, or a new image for an
    /// image widget (a managed copy is taken; null keeps the current one). The kind does not change.
    /// </summary>
    public void UpdateWidget(long profileId, long widgetId, string? target, string? image, GridClock? clock = null,
        GridAnalogClock? analog = null, GridPlayTime? playTime = null, GridWidgetLook? look = null)
    {
        var widget = Widgets(profileId).FirstOrDefault(item => item.Id == widgetId) ?? throw new KeyNotFoundException();
        if ((widget.Kind is GridWidgetKind.App or GridWidgetKind.Music) != (target is not null) || target is { Length: > 100 }
            || image is not null && widget.Kind != GridWidgetKind.Image || clock is not null && widget.Kind != GridWidgetKind.Clock
            || analog is not null && widget.Kind != GridWidgetKind.AnalogClock || playTime is not null && widget.Kind != GridWidgetKind.PlayTime
            || look is not null && !GridWidgetLook.Supports(widget.Kind))
            throw new ArgumentException("Invalid widget.", nameof(target));
        string? media = image is null ? widget.Media : StoreWidgetMedia(image);
        using var connection = _database.Open();
        using var command = new SqliteCommand("UPDATE grid_widgets SET target=$target, media=$media, clock=COALESCE($clock, clock), analog_clock=COALESCE($analog, analog_clock), play_time=COALESCE($play, play_time), look=COALESCE($look, look) WHERE id=$id AND profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$id", widgetId);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$target", (object?)target ?? DBNull.Value);
        command.Parameters.AddWithValue("$media", (object?)media ?? DBNull.Value);
        command.Parameters.AddWithValue("$clock", ClockValue(clock));
        command.Parameters.AddWithValue("$analog", AnalogValue(analog));
        command.Parameters.AddWithValue("$play", PlayTimeValue(playTime));
        command.Parameters.AddWithValue("$look", LookValue(look, widget.Kind));
        command.ExecuteNonQuery();
    }

    private static object LookValue(GridWidgetLook? look, GridWidgetKind kind) =>
        look is null ? DBNull.Value : JsonSerializer.Serialize(look.Normalized(kind));

    private static object ClockValue(GridClock? clock) =>
        clock is null ? DBNull.Value : JsonSerializer.Serialize(clock.Normalized());

    private static object AnalogValue(GridAnalogClock? clock) =>
        clock is null ? DBNull.Value : JsonSerializer.Serialize(clock.Normalized());

    private static object PlayTimeValue(GridPlayTime? options) =>
        options is null ? DBNull.Value : JsonSerializer.Serialize(options.Normalized());

    private string StoreWidgetMedia(string image) =>
        GridColors.IsMediaName(image) && _database.GridMedia.PathOf(image) is not null ? image : _database.Packages.StoreMedia(image);

    /// <summary>Changes the number of cells a widget takes; only the sizes its kind allows.</summary>
    public void ResizeWidget(long profileId, long widgetId, int width, int height)
    {
        var widget = Widgets(profileId).FirstOrDefault(item => item.Id == widgetId) ?? throw new KeyNotFoundException();
        if (!GridWidget.Sizes(widget.Kind).Contains((width, height)))
            throw new ArgumentOutOfRangeException(nameof(width));
        using var connection = _database.Open();
        using var command = new SqliteCommand("UPDATE grid_widgets SET width=$width, height=$height WHERE id=$id AND profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$id", widgetId);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$width", width);
        command.Parameters.AddWithValue("$height", height);
        command.ExecuteNonQuery();
    }

    /// <summary>
    /// Saves the layout as placed on screen: each cell keeps the slot it is shown in, so wide widgets and gaps stay where
    /// they are seen. <paramref name="cells"/> pairs each arrangement slot with its on-screen cell index.
    /// </summary>
    public void SavePlaced(long profileId, IReadOnlyList<GridItem?> arrangement, IReadOnlyList<(int Slot, int Cell)> cells)
    {
        int length = cells.Count == 0 ? 0 : cells.Max(cell => cell.Cell) + 1;
        if (length > SlotLimit + 1)
            throw new InvalidOperationException("The layout is full.");
        var slots = new List<(long? Game, long? Folder, long? Widget)?>(new (long?, long?, long?)?[length]);
        foreach (var (slot, cell) in cells)
        {
            if (slot < 0 || slot >= arrangement.Count || arrangement[slot] is not { } item || cell < 0 || slots[cell] is not null)
                throw new ArgumentOutOfRangeException(nameof(cells));
            slots[cell] = (item.Game?.Id, item.Folder?.Id, item.Widget?.Id);
        }
        Save(profileId, slots);
    }

    /// <summary>The icon chosen for each game of a profile; games without an entry follow the Grid default.</summary>
    public IReadOnlyDictionary<long, GridGameIcon> GameIcons(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id, style, background FROM grid_game_icons WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var icons = new Dictionary<long, GridGameIcon>();
        while (reader.Read())
        {
            var style = (GridIconStyle)reader.GetInt32(1);
            icons[reader.GetInt64(0)] = new GridGameIcon(reader.GetInt64(0), Enum.IsDefined(style) ? style : GridIconStyle.Auto,
                GridAppearance.BackgroundFromJson(reader.IsDBNull(2) ? null : reader.GetString(2)));
        }
        return icons;
    }

    /// <summary>
    /// Sets the icon of one game. A background image is copied into managed storage. Auto without a background removes
    /// the entry so the game follows the Grid default again.
    /// </summary>
    public void SetGameIcon(long profileId, long gameId, GridIconStyle style, GridIconBackground? background)
    {
        if (!Enum.IsDefined(style))
            throw new ArgumentOutOfRangeException(nameof(style));
        if (background is { Kind: GridIconBackgroundKind.Image, Image: { } image } && !(GridColors.IsMediaName(image) && _database.GridMedia.PathOf(image) is not null))
            background = background with { Image = _database.GridMedia.Import(image) };
        using (var connection = _database.Open())
        {
            using var command = style == GridIconStyle.Auto && background is null
                ? new SqliteCommand("DELETE FROM grid_game_icons WHERE profile_id=$profile AND game_id=$game;", connection)
                : new SqliteCommand("""
                    INSERT INTO grid_game_icons(profile_id, game_id, style, background) VALUES($profile, $game, $style, $background)
                    ON CONFLICT(profile_id, game_id) DO UPDATE SET style=excluded.style, background=excluded.background;
                    """, connection);
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$game", gameId);
            command.Parameters.AddWithValue("$style", (int)style);
            command.Parameters.AddWithValue("$background", background is null ? DBNull.Value : GridAppearance.BackgroundToJson(background));
            command.ExecuteNonQuery();
        }
        _database.GridMedia.PruneUnused();
    }

    /// <summary>Removes a widget and its image copy when no other widget uses it.</summary>
    public void DeleteWidget(long profileId, long widgetId)
    {
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("DELETE FROM grid_widgets WHERE id=$id AND profile_id=$profile;", connection))
        {
            command.Parameters.AddWithValue("$id", widgetId);
            command.Parameters.AddWithValue("$profile", profileId);
            if (command.ExecuteNonQuery() != 1)
                throw new KeyNotFoundException();
        }
        _database.GridMedia.PruneUnused();
    }
}
