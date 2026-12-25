using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed class LauncherBackups(LauncherDatabase database)
{
    public const string Extension = ".plbackup";

    public void Export(string destination)
    {
        string path = BackupPath(destination);
        string staged = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var source = database.Open())
            using (var output = OpenFile(staged, SqliteOpenMode.ReadWriteCreate))
            {
                source.BackupDatabase(output);
                ExcludeDownloadQueue(output);
            }
            File.Move(staged, path, overwrite: false);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    public void Restore(string backup)
    {
        string path = BackupPath(backup);
        // Keep an independent snapshot so the bytes validated are the bytes restored.
        string staged = database.FilePath + ".restore-" + Guid.NewGuid().ToString("N");
        try
        {
            using var candidate = OpenFile(staged, SqliteOpenMode.ReadWriteCreate);
            using (var source = OpenFile(path, SqliteOpenMode.ReadOnly))
                source.BackupDatabase(candidate);
            Validate(candidate);
            using (var transaction = candidate.BeginTransaction())
            {
                LauncherDatabase.Migrate(candidate, transaction);
                transaction.Commit();
            }
            ExcludeDownloadQueue(candidate);
            using var live = database.Open();
            CopyWhenFree(candidate, live);
        }
        finally
        {
            File.Delete(staged);
        }
    }

    /// <summary>
    /// The copy into the live database needs it free for a moment: a read by the interface at that instant makes
    /// SQLite answer "busy" (it was the intermittent restore failure, P-R0-06). A busy copy writes nothing, so it is
    /// retried for a few seconds before giving up.
    /// </summary>
    internal static void CopyWhenFree(SqliteConnection source, SqliteConnection destination, int attempts = 50, int waitMilliseconds = 100)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                source.BackupDatabase(destination);
                return;
            }
            catch (SqliteException error) when (error.SqliteErrorCode is 5 or 6 && attempt < attempts)
            {
                Thread.Sleep(waitMilliseconds);
            }
        }
    }

    public void Reset()
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        using var clear = new SqliteCommand("""
            PRAGMA secure_delete = ON;
            DELETE FROM resource_downloads;
            DELETE FROM game_sessions;
            DELETE FROM grid_preferences;
            DELETE FROM grid_cells;
            DELETE FROM grid_folder_games;
            DELETE FROM grid_folders;
            DELETE FROM grid_widgets;
            DELETE FROM grid_game_icons;
            DELETE FROM manual_positions;
            DELETE FROM game_soundtracks;
            DELETE FROM game_videos;
            DELETE FROM game_theme_streams;
            DELETE FROM video_preferences;
            DELETE FROM package_choices;
            DELETE FROM external_apps;
            DELETE FROM windows_preferences;
            DELETE FROM music_plays;
            DELETE FROM music_playlist_tracks;
            DELETE FROM music_playlists;
            DELETE FROM music_favorite_tracks;
            DELETE FROM music_favorite_albums;
            DELETE FROM music_tracks;
            DELETE FROM music_art_origins;
            DELETE FROM music_albums;
            DELETE FROM music_preferences;
            DELETE FROM xmb_game_representations;
            DELETE FROM xmb_preferences;
            DELETE FROM panel_preferences;
            DELETE FROM wii_preferences;
            DELETE FROM spiral_preferences;
            DELETE FROM console_preferences;
            DELETE FROM console_tutorials;
            DELETE FROM wii_channels;
            DELETE FROM wii_notes;
            DELETE FROM shelf_decorations;
            DELETE FROM shelf_logos;
            DELETE FROM artwork_providers;
            DELETE FROM music_artwork_priority;
            DELETE FROM vinyl_search_settings;
            DELETE FROM vinyl_search_usage;
            DELETE FROM game_display_platforms;
            DELETE FROM game_artwork_locks;
            DELETE FROM physical_preferences;
            DELETE FROM shelf_game_positions;
            DELETE FROM shelf_rows;
            DELETE FROM user_collection_games;
            DELETE FROM user_collections;
            DELETE FROM shelf_preferences;
            DELETE FROM game_physical_dimensions;
            DELETE FROM game_physical_formats;
            DELETE FROM game_emulator_arguments;
            DELETE FROM game_emulator_choice;
            DELETE FROM emulators;
            DELETE FROM metadata_requests;
            DELETE FROM metadata_preferences;
            DELETE FROM app_state;
            DELETE FROM control_preferences;
            DELETE FROM control_shortcuts;
            DELETE FROM artwork_preferences;
            DELETE FROM resource_storage_settings;
            DELETE FROM steam_scan_settings;
            DELETE FROM epic_scan_settings;
            DELETE FROM game_exclusions;
            DELETE FROM game_media;
            DELETE FROM media_objects;
            DELETE FROM games;
            DELETE FROM profiles;
            """, connection, transaction);
        clear.ExecuteNonQuery();
        transaction.Commit();
        database.Resources.PruneAfterWrite();
        database.GridMedia.PruneUnused();
        try { database.Presentation.Clear(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void ExcludeDownloadQueue(SqliteConnection connection)
    {
        using var command = new SqliteCommand("PRAGMA secure_delete=ON; DELETE FROM resource_downloads; DELETE FROM metadata_requests; VACUUM;", connection);
        command.ExecuteNonQuery();
    }

    private static void Validate(SqliteConnection candidate)
    {
        using var signature = new SqliteCommand("PRAGMA application_id;", candidate);
        using var version = new SqliteCommand("PRAGMA user_version;", candidate);
        if (!Equals(signature.ExecuteScalar(), (long)LauncherDatabase.ApplicationId)
            || version.ExecuteScalar() is not long sourceVersion
            || sourceVersion < 3 || sourceVersion > LauncherDatabase.SchemaVersion)
            throw new InvalidDataException("Unsupported launcher backup.");

        using var expected = new SqliteConnection("Data Source=:memory:");
        expected.Open();
        using (var transaction = expected.BeginTransaction())
        {
            LauncherDatabase.Migrate(expected, transaction, (int)sourceVersion);
            transaction.Commit();
        }
        if (!Schema(candidate).SequenceEqual(Schema(expected)))
            throw new InvalidDataException("Unexpected launcher backup schema.");

        using var integrity = new SqliteCommand("PRAGMA integrity_check(1);", candidate);
        if (integrity.ExecuteScalar() is not "ok")
            throw new InvalidDataException("Damaged launcher backup.");
        using var references = new SqliteCommand("PRAGMA foreign_key_check;", candidate);
        using var issues = references.ExecuteReader();
        if (issues.Read())
            throw new InvalidDataException("Damaged launcher backup.");
    }

    private static List<(string Name, string Sql)> Schema(SqliteConnection connection)
    {
        using var query = new SqliteCommand("""
            SELECT name, coalesce(sql, '') FROM sqlite_schema ORDER BY name;
            """, connection);
        using var reader = query.ExecuteReader();
        var schema = new List<(string, string)>();
        while (reader.Read())
            schema.Add((reader.GetString(0), reader.GetString(1)));
        return schema;
    }

    private static SqliteConnection OpenFile(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false
        }.ToString());
        try
        {
            connection.Open();
            using var settings = new SqliteCommand("PRAGMA trusted_schema=OFF;", connection);
            settings.ExecuteNonQuery();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private static string BackupPath(string path)
    {
        path = Path.GetFullPath(path.Trim());
        if (!Path.GetExtension(path).Equals(Extension, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Unsupported backup extension.", nameof(path));
        return path;
    }
}
