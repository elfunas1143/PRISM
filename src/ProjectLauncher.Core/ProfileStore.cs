using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed class ProfileStore
{
    private const int SchemaVersion = 1;
    private readonly string _connectionString;

    public ProfileStore(string path)
    {
        string absolutePath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(absolutePath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = absolutePath,
            ForeignKeys = true,
            Pooling = false
        }.ToString();

        using var connection = Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var version = Command(connection, "PRAGMA user_version;", transaction);
        long currentVersion = (long)version.ExecuteScalar()!;
        if (currentVersion > SchemaVersion)
            throw new UnsupportedSchemaException();
        if (currentVersion == 0)
        {
            using var migration = Command(connection, """
                CREATE TABLE profiles (
                    id INTEGER PRIMARY KEY,
                    name TEXT NOT NULL,
                    language INTEGER NOT NULL CHECK(language IN (1, 2)),
                    interfaces INTEGER NOT NULL CHECK(interfaces BETWEEN 1 AND 7),
                    startup INTEGER NOT NULL CHECK(startup IN (1, 2, 4) AND (interfaces & startup) != 0)
                );
                CREATE TABLE app_state (
                    id INTEGER PRIMARY KEY CHECK(id = 1),
                    active_profile INTEGER NOT NULL REFERENCES profiles(id)
                );
                PRAGMA user_version = 1;
                """, transaction);
            migration.ExecuteNonQuery();
        }

        transaction.Commit();
    }

    public LauncherProfile? GetActiveProfile()
    {
        using var connection = Open();
        using var command = Command(connection, """
            SELECT p.id, p.name, p.language, p.interfaces, p.startup
            FROM profiles p JOIN app_state s ON s.active_profile = p.id
            WHERE s.id = 1;
            """);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadProfile(reader) : null;
    }

    public IReadOnlyList<LauncherProfile> ListProfiles()
    {
        using var connection = Open();
        using var command = Command(connection, "SELECT id, name, language, interfaces, startup FROM profiles ORDER BY id;");
        using var reader = command.ExecuteReader();
        var profiles = new List<LauncherProfile>();
        while (reader.Read())
            profiles.Add(ReadProfile(reader));
        return profiles;
    }

    public long CreateAndActivate(string name, ProfileSettings settings)
    {
        name = name.Trim();
        if (name.Length is < 1 or > 64)
            throw new ArgumentOutOfRangeException(nameof(name));
        settings.Validate();

        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        using var insert = Command(connection, """
            INSERT INTO profiles(name, language, interfaces, startup)
            VALUES($name, $language, $interfaces, $startup)
            RETURNING id;
            """, transaction);
        insert.Parameters.AddWithValue("$name", name);
        BindSettings(insert, settings);
        long id = (long)insert.ExecuteScalar()!;
        SetActive(connection, id, transaction);
        transaction.Commit();
        return id;
    }

    public void Activate(long id)
    {
        using var connection = Open();
        SetActive(connection, id, null);
    }

    public void UpdateSettings(long id, ProfileSettings settings)
    {
        settings.Validate();
        using var connection = Open();
        using var command = Command(connection, """
            UPDATE profiles SET language=$language, interfaces=$interfaces, startup=$startup WHERE id=$id;
            """);
        command.Parameters.AddWithValue("$id", id);
        BindSettings(command, settings);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
    }

    private SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static void SetActive(SqliteConnection connection, long id, SqliteTransaction? transaction)
    {
        using var command = Command(connection, """
            INSERT INTO app_state(id, active_profile)
            SELECT 1, id FROM profiles WHERE id = $profile
            ON CONFLICT(id) DO UPDATE SET active_profile = excluded.active_profile;
            """, transaction);
        command.Parameters.AddWithValue("$profile", id);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
    }

    private static SqliteCommand Command(SqliteConnection connection, string sql, SqliteTransaction? transaction = null) =>
        new(sql, connection, transaction);

    private static void BindSettings(SqliteCommand command, ProfileSettings settings)
    {
        command.Parameters.AddWithValue("$language", (int)settings.Language);
        command.Parameters.AddWithValue("$interfaces", (int)settings.Interfaces);
        command.Parameters.AddWithValue("$startup", (int)settings.StartupInterface);
    }

    private static LauncherProfile ReadProfile(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1),
        new ProfileSettings((LauncherLanguage)reader.GetInt32(2), (LauncherInterface)reader.GetInt32(3),
            (LauncherInterface)reader.GetInt32(4)));
}

public sealed class UnsupportedSchemaException : Exception;
