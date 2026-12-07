using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed record GridShape(int Columns, int Rows)
{
    public int PageCapacity => Columns * Rows;

    public static GridShape For(GridTileSize size) => size switch
    {
        GridTileSize.Small => new(8, 4),
        GridTileSize.Large => new(4, 2),
        _ => new(6, 3)
    };
}

/// <summary>
/// The free Grid layout of each profile: games keep the slot the user gave them and gaps stay where they were left.
/// Games without a slot follow the last placed one in the order they are given, so new games never fill a gap.
/// </summary>
public sealed class GridLayouts
{
    public const int SlotLimit = 999_999;
    private readonly LauncherDatabase _database;

    internal GridLayouts(LauncherDatabase database) => _database = database;

    public bool IsCustom(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT EXISTS(SELECT 1 FROM grid_cells WHERE profile_id=$profile);", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        return (long)command.ExecuteScalar()! == 1;
    }

    /// <summary>Places the games in their saved slots. Null entries are gaps; there are no trailing gaps.</summary>
    public IReadOnlyList<GameEntry?> Arrange(long profileId, IReadOnlyList<GameEntry> games)
    {
        var saved = ReadSlots(profileId);
        var byId = games.ToDictionary(game => game.Id);
        var slots = new SortedDictionary<int, GameEntry>();
        foreach (var (slot, game) in saved)
        {
            if (byId.TryGetValue(game, out var entry))
                slots[slot] = entry;
        }
        int next = slots.Count == 0 ? 0 : slots.Keys.Max() + 1;
        var placed = slots.Values.Select(game => game.Id).ToHashSet();
        foreach (var game in games.Where(game => !placed.Contains(game.Id)))
            slots[next++] = game;
        var result = new GameEntry?[slots.Count == 0 ? 0 : slots.Keys.Max() + 1];
        foreach (var (slot, game) in slots)
            result[slot] = game;
        return result;
    }

    /// <summary>Moves a game to another slot. An occupied target swaps both games.</summary>
    public void Move(long profileId, IReadOnlyList<GameEntry?> arrangement, int from, int to)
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
    public void InsertGap(long profileId, IReadOnlyList<GameEntry?> arrangement, int slot)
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
    public void RemoveGap(long profileId, IReadOnlyList<GameEntry?> arrangement, int slot)
    {
        if (slot < 0 || slot >= arrangement.Count || arrangement[slot] is not null)
            throw new ArgumentOutOfRangeException(nameof(slot));
        var slots = ToList(arrangement, arrangement.Count);
        slots.RemoveAt(slot);
        Save(profileId, slots);
    }

    /// <summary>Forgets the custom layout so the Grid returns to the collection order.</summary>
    public void Reset(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM grid_cells WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.ExecuteNonQuery();
    }

    private static List<long?> ToList(IReadOnlyList<GameEntry?> arrangement, int length)
    {
        var slots = arrangement.Select(game => game?.Id).ToList();
        while (slots.Count < length)
            slots.Add(null);
        return slots;
    }

    private void Save(long profileId, IReadOnlyList<long?> slots)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var clear = new SqliteCommand("DELETE FROM grid_cells WHERE profile_id=$profile;", connection, transaction))
        {
            clear.Parameters.AddWithValue("$profile", profileId);
            clear.ExecuteNonQuery();
        }
        using var insert = new SqliteCommand("INSERT INTO grid_cells(profile_id, slot, game_id) VALUES($profile, $slot, $game);", connection, transaction);
        var profile = insert.Parameters.AddWithValue("$profile", profileId);
        var slotParameter = insert.Parameters.Add("$slot", SqliteType.Integer);
        var game = insert.Parameters.Add("$game", SqliteType.Integer);
        for (int slot = 0; slot < slots.Count; slot++)
        {
            if (slots[slot] is not { } id)
                continue;
            slotParameter.Value = slot;
            game.Value = id;
            insert.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    private List<(int Slot, long Game)> ReadSlots(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT slot, game_id FROM grid_cells WHERE profile_id=$profile ORDER BY slot;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var slots = new List<(int, long)>();
        while (reader.Read())
            slots.Add((reader.GetInt32(0), reader.GetInt64(1)));
        return slots;
    }
}
