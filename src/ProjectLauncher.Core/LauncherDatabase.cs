using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed class LauncherDatabase
{
    private static readonly string[] Migrations =
    [
        """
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
        """,
        """
        CREATE TABLE games (
            id INTEGER PRIMARY KEY,
            source INTEGER NOT NULL CHECK(source BETWEEN 1 AND 3),
            location TEXT NOT NULL,
            location_key TEXT NOT NULL,
            title TEXT NOT NULL,
            title_key TEXT NOT NULL,
            platform TEXT NOT NULL,
            platform_key TEXT NOT NULL,
            edition TEXT NOT NULL,
            edition_key TEXT NOT NULL,
            UNIQUE(source, location_key, platform_key, edition_key)
        );
        CREATE INDEX games_title ON games(title_key, id);
        """
    ];

    private readonly string _connectionString;

    public LauncherDatabase(string path)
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
        using var version = new SqliteCommand("PRAGMA user_version;", connection, transaction);
        long currentVersion = (long)version.ExecuteScalar()!;
        if (currentVersion < 0 || currentVersion > Migrations.Length)
            throw new UnsupportedSchemaException();
        for (int index = (int)currentVersion; index < Migrations.Length; index++)
        {
            using var migration = new SqliteCommand(Migrations[index] + $"\nPRAGMA user_version = {index + 1};", connection, transaction);
            migration.ExecuteNonQuery();
        }

        transaction.Commit();
        Profiles = new ProfileStore(this);
        Library = new LibraryStore(this);
    }

    public ProfileStore Profiles { get; }
    public LibraryStore Library { get; }

    internal SqliteConnection Open()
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
}

public sealed class UnsupportedSchemaException : Exception;
