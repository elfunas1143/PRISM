using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed record EmulatorPlatform(string Platform, bool IsDefault);

public sealed record Emulator(long Id, string Name, string Executable, string Arguments, IReadOnlyList<EmulatorPlatform> Platforms);

public sealed record EmulatorDraft(string Name, string Executable, string Arguments, IReadOnlyList<EmulatorPlatform> Platforms);

/// <summary>The emulator and argument template that a ROM game will use.</summary>
public sealed record EmulatorLaunch(Emulator Emulator, string Arguments);

public sealed class InvalidEmulatorException(string field) : ArgumentException($"Invalid emulator {field}.", field);

/// <summary>Installed emulators added by the user. Several per platform are allowed and one of them is the default.</summary>
public sealed class EmulatorStore
{
    public const string DefaultArguments = "{rom}";
    private const int NameLimit = 80;
    private const int ArgumentLimit = 1000;
    private readonly LauncherDatabase _database;

    internal EmulatorStore(LauncherDatabase database) => _database = database;

    public IReadOnlyList<Emulator> List()
    {
        using var connection = _database.Open();
        return Read(connection, null, null);
    }

    public Emulator? Get(long id)
    {
        using var connection = _database.Open();
        return Read(connection, null, id).SingleOrDefault();
    }

    public IReadOnlyList<Emulator> ForPlatform(string platform)
    {
        string key = LibraryStore.Fold(platform.Trim());
        return List().Where(emulator => emulator.Platforms.Any(item => LibraryStore.Fold(item.Platform) == key))
            .OrderByDescending(emulator => emulator.Platforms.Any(item => item.IsDefault && LibraryStore.Fold(item.Platform) == key))
            .ThenBy(emulator => emulator.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    /// <summary>Adds or replaces an emulator. A platform without a default takes this emulator as its default.</summary>
    public long Save(long? id, EmulatorDraft draft)
    {
        string name = draft.Name.Trim();
        if (name.Length is < 1 or > NameLimit)
            throw new InvalidEmulatorException("name");
        string executable = draft.Executable.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(executable) || executable.StartsWith(@"\\", StringComparison.Ordinal)
            || !Path.GetExtension(executable).Equals(".exe", StringComparison.OrdinalIgnoreCase))
            throw new InvalidEmulatorException("executable");
        executable = Path.GetFullPath(executable);
        if (!File.Exists(executable))
            throw new FileNotFoundException("The emulator executable was not found.", executable);
        if (!GameLauncher.IsWindowsExecutable(executable))
            throw new InvalidEmulatorException("executable");
        string arguments = ValidateArguments(draft.Arguments.Trim().Length == 0 ? DefaultArguments : draft.Arguments);
        var platforms = draft.Platforms
            .Select(item => item with { Platform = item.Platform.Trim() })
            .GroupBy(item => LibraryStore.Fold(item.Platform))
            .Select(group => new EmulatorPlatform(group.First().Platform, group.Any(item => item.IsDefault)))
            .ToArray();
        if (platforms.Length == 0 || platforms.Any(item => item.Platform.Length is < 1 or > 160))
            throw new InvalidEmulatorException("platforms");

        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using (var duplicate = new SqliteCommand("SELECT 1 FROM emulators WHERE name_key=$key AND ($id IS NULL OR id<>$id);", connection, transaction))
        {
            duplicate.Parameters.AddWithValue("$key", LibraryStore.Fold(name));
            duplicate.Parameters.AddWithValue("$id", (object?)id ?? DBNull.Value);
            if (duplicate.ExecuteScalar() is not null)
                throw new InvalidEmulatorException("name");
        }
        using (var write = new SqliteCommand(id is null
            ? "INSERT INTO emulators(name,name_key,executable,arguments) VALUES($name,$key,$exe,$args) RETURNING id;"
            : "UPDATE emulators SET name=$name,name_key=$key,executable=$exe,arguments=$args WHERE id=$id RETURNING id;", connection, transaction))
        {
            write.Parameters.AddWithValue("$name", name);
            write.Parameters.AddWithValue("$key", LibraryStore.Fold(name));
            write.Parameters.AddWithValue("$exe", executable);
            write.Parameters.AddWithValue("$args", arguments);
            write.Parameters.AddWithValue("$id", (object?)id ?? DBNull.Value);
            id = write.ExecuteScalar() as long? ?? throw new KeyNotFoundException();
        }

        var previous = ReadPlatforms(connection, transaction, id.Value).Select(item => LibraryStore.Fold(item.Platform)).ToHashSet();
        Execute(connection, transaction, "DELETE FROM emulator_platforms WHERE emulator_id=$id;", ("$id", id.Value));
        foreach (var platform in platforms)
        {
            string key = LibraryStore.Fold(platform.Platform);
            if (platform.IsDefault)
                Execute(connection, transaction, "UPDATE emulator_platforms SET is_default=0 WHERE platform_key=$key;", ("$key", key));
            using var add = new SqliteCommand("""
                INSERT INTO emulator_platforms(emulator_id,platform,platform_key,is_default)
                VALUES($id,$platform,$key,$default OR NOT EXISTS(SELECT 1 FROM emulator_platforms WHERE platform_key=$key AND is_default=1));
                """, connection, transaction);
            add.Parameters.AddWithValue("$id", id.Value);
            add.Parameters.AddWithValue("$platform", platform.Platform);
            add.Parameters.AddWithValue("$key", key);
            add.Parameters.AddWithValue("$default", platform.IsDefault);
            add.ExecuteNonQuery();
            previous.Remove(key);
        }
        foreach (string removed in previous)
            PromoteDefault(connection, transaction, removed);
        transaction.Commit();
        return id.Value;
    }

    /// <summary>Leaves a console without an emulator; the emulators that opened it stay with their other consoles.</summary>
    public void ClearPlatform(string platform)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        Execute(connection, transaction, "DELETE FROM emulator_platforms WHERE platform_key=$key;", ("$key", LibraryStore.Fold(platform)));
        transaction.Commit();
    }

    public void Delete(long id)
    {
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        var platforms = ReadPlatforms(connection, transaction, id);
        if (Execute(connection, transaction, "DELETE FROM emulators WHERE id=$id;", ("$id", id)) != 1)
            throw new KeyNotFoundException();
        foreach (var platform in platforms)
            PromoteDefault(connection, transaction, LibraryStore.Fold(platform.Platform));
        transaction.Commit();
    }

    /// <summary>The emulator chosen for this game, if any; null means the platform default.</summary>
    public long? GetGameEmulator(long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT emulator_id FROM game_emulator_choice WHERE game_id=$game;", connection);
        command.Parameters.AddWithValue("$game", gameId);
        return command.ExecuteScalar() as long?;
    }

    /// <summary>Custom arguments for this game with one emulator; null means the emulator template.</summary>
    public string? GetGameArguments(long gameId, long emulatorId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT arguments FROM game_emulator_arguments WHERE game_id=$game AND emulator_id=$emulator;", connection);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$emulator", emulatorId);
        return command.ExecuteScalar() as string;
    }

    /// <summary>Saves the emulator for a game (null for the platform default) and its custom arguments with that emulator.</summary>
    public void SaveGameSettings(long gameId, long? emulatorId, long argumentsEmulatorId, string? arguments)
    {
        string? custom = string.IsNullOrWhiteSpace(arguments) ? null : ValidateArguments(arguments);
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        if (emulatorId is null)
            Execute(connection, transaction, "DELETE FROM game_emulator_choice WHERE game_id=$game;", ("$game", gameId));
        else
            Execute(connection, transaction, """
                INSERT INTO game_emulator_choice(game_id,emulator_id) VALUES($game,$emulator)
                ON CONFLICT(game_id) DO UPDATE SET emulator_id=excluded.emulator_id;
                """, ("$game", gameId), ("$emulator", emulatorId.Value));
        if (custom is null)
            Execute(connection, transaction, "DELETE FROM game_emulator_arguments WHERE game_id=$game AND emulator_id=$emulator;",
                ("$game", gameId), ("$emulator", argumentsEmulatorId));
        else
            Execute(connection, transaction, """
                INSERT INTO game_emulator_arguments(game_id,emulator_id,arguments) VALUES($game,$emulator,$arguments)
                ON CONFLICT(game_id,emulator_id) DO UPDATE SET arguments=excluded.arguments;
                """, ("$game", gameId), ("$emulator", argumentsEmulatorId), ("$arguments", custom));
        transaction.Commit();
    }

    /// <summary>Picks the emulator for a ROM game: its own choice, otherwise the platform default.</summary>
    public EmulatorLaunch? Resolve(GameEntry game)
    {
        if (game.Source != GameSource.Rom)
            return null;
        Emulator? emulator = GetGameEmulator(game.Id) is { } chosen ? Get(chosen) : null;
        emulator ??= ForPlatform(game.Platform).FirstOrDefault(item =>
            item.Platforms.Any(platform => platform.IsDefault && LibraryStore.Fold(platform.Platform) == LibraryStore.Fold(game.Platform)));
        return emulator is null ? null : new EmulatorLaunch(emulator, GetGameArguments(game.Id, emulator.Id) ?? emulator.Arguments);
    }

    public static string ValidateArguments(string template)
    {
        string value = template.Trim();
        if (value.Length > ArgumentLimit || value.Any(char.IsControl) || !TrySplit(value, out _))
            throw new InvalidEmulatorException("arguments");
        return value;
    }

    /// <summary>
    /// Splits a template into separate arguments: spaces separate them and double quotes group text.
    /// Each argument is passed to the emulator as is, so no shell ever interprets the ROM path.
    /// </summary>
    public static bool TrySplit(string template, out IReadOnlyList<string> arguments)
    {
        var result = new List<string>();
        var current = new System.Text.StringBuilder();
        bool quoted = false;
        bool pending = false;
        foreach (char character in template)
        {
            if (character == '"')
            {
                quoted = !quoted;
                pending = true;
            }
            else if (char.IsWhiteSpace(character) && !quoted)
            {
                if (pending)
                    result.Add(current.ToString());
                current.Clear();
                pending = false;
            }
            else
            {
                current.Append(character);
                pending = true;
            }
        }
        if (pending)
            result.Add(current.ToString());
        arguments = result;
        return !quoted;
    }

    public static IReadOnlyList<string> Expand(string template, string rom)
    {
        if (!TrySplit(template, out var parts))
            throw new InvalidEmulatorException("arguments");
        string folder = Path.GetDirectoryName(rom) ?? "";
        string name = Path.GetFileNameWithoutExtension(rom);
        return parts.Select(part => part.Replace("{rom}", rom, StringComparison.OrdinalIgnoreCase)
            .Replace("{romdir}", folder, StringComparison.OrdinalIgnoreCase)
            .Replace("{romname}", name, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    private static void PromoteDefault(SqliteConnection connection, SqliteTransaction transaction, string key) =>
        Execute(connection, transaction, """
            UPDATE emulator_platforms SET is_default=1
            WHERE platform_key=$key AND NOT EXISTS(SELECT 1 FROM emulator_platforms WHERE platform_key=$key AND is_default=1)
              AND emulator_id=(SELECT min(emulator_id) FROM emulator_platforms WHERE platform_key=$key);
            """, ("$key", key));

    private static int Execute(SqliteConnection connection, SqliteTransaction transaction, string sql, params (string Name, object Value)[] values)
    {
        using var command = new SqliteCommand(sql, connection, transaction);
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value);
        return command.ExecuteNonQuery();
    }

    private static List<EmulatorPlatform> ReadPlatforms(SqliteConnection connection, SqliteTransaction? transaction, long id)
    {
        using var command = new SqliteCommand("SELECT platform,is_default FROM emulator_platforms WHERE emulator_id=$id ORDER BY platform_key;",
            connection, transaction);
        command.Parameters.AddWithValue("$id", id);
        using var reader = command.ExecuteReader();
        var platforms = new List<EmulatorPlatform>();
        while (reader.Read())
            platforms.Add(new EmulatorPlatform(reader.GetString(0), reader.GetBoolean(1)));
        return platforms;
    }

    private static List<Emulator> Read(SqliteConnection connection, SqliteTransaction? transaction, long? id)
    {
        using var command = new SqliteCommand("SELECT id,name,executable,arguments FROM emulators WHERE $id IS NULL OR id=$id ORDER BY name_key;",
            connection, transaction);
        command.Parameters.AddWithValue("$id", (object?)id ?? DBNull.Value);
        var rows = new List<(long Id, string Name, string Executable, string Arguments)>();
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                rows.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }
        return rows.Select(row => new Emulator(row.Id, row.Name, row.Executable, row.Arguments,
            ReadPlatforms(connection, transaction, row.Id))).ToList();
    }
}
