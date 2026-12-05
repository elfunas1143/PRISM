using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed class ProfileStore
{
    private readonly LauncherDatabase _database;

    public ProfileStore(string path) : this(new LauncherDatabase(path)) { }

    internal ProfileStore(LauncherDatabase database) => _database = database;

    public LauncherProfile? GetActiveProfile()
    {
        using var connection = _database.Open();
        using var command = Command(connection, """
            SELECT p.id, p.name, p.language, p.interfaces, p.startup, p.text_percent, p.high_contrast, p.reduce_motion, p.fps
            FROM profiles p JOIN app_state s ON s.active_profile = p.id
            WHERE s.id = 1;
            """);
        using var reader = command.ExecuteReader();
        return reader.Read() ? ReadProfile(reader) : null;
    }

    public IReadOnlyList<LauncherProfile> ListProfiles()
    {
        using var connection = _database.Open();
        using var command = Command(connection, """
            SELECT id, name, language, interfaces, startup, text_percent, high_contrast, reduce_motion, fps
            FROM profiles ORDER BY id;
            """);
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

        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var insert = Command(connection, """
            INSERT INTO profiles(name, language, interfaces, startup, text_percent, high_contrast, reduce_motion, fps)
            VALUES($name, $language, $interfaces, $startup, $textPercent, $contrast, $motion, $fps)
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
        using var connection = _database.Open();
        SetActive(connection, id, null);
    }

    public void UpdateSettings(long id, ProfileSettings settings)
    {
        settings.Validate();
        using var connection = _database.Open();
        using var command = Command(connection, """
            UPDATE profiles SET language=$language, interfaces=$interfaces, startup=$startup, text_percent=$textPercent,
                high_contrast=$contrast, reduce_motion=$motion, fps=$fps WHERE id=$id;
            """);
        command.Parameters.AddWithValue("$id", id);
        BindSettings(command, settings);
        if (command.ExecuteNonQuery() != 1)
            throw new KeyNotFoundException();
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
        command.Parameters.AddWithValue("$textPercent", settings.Display.TextPercent);
        command.Parameters.AddWithValue("$contrast", settings.Display.HighContrast);
        command.Parameters.AddWithValue("$motion", settings.Display.ReduceMotion);
        command.Parameters.AddWithValue("$fps", settings.Display.Fps);
    }

    private static LauncherProfile ReadProfile(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1),
        new ProfileSettings((LauncherLanguage)reader.GetInt32(2), (LauncherInterface)reader.GetInt32(3),
            (LauncherInterface)reader.GetInt32(4))
        {
            Display = new DisplayPreferences(reader.GetInt32(5), reader.GetBoolean(6), reader.GetBoolean(7), reader.GetInt32(8))
        });
}
