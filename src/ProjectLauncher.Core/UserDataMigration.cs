using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>Raised when a data migration must not go ahead; nothing has been written to the destination.</summary>
public sealed class DataMigrationException(string message) : Exception(message);

/// <summary>What a data migration copied and checked.</summary>
public sealed record DataMigrationReport(string Source, string Destination, int Files, long Bytes, int SchemaVersion,
    IReadOnlyDictionary<string, long> Rows, DateTimeOffset Finished);

/// <summary>
/// Copies a data folder to a new, empty location (R1: from a portable build into the persistent <c>user-data</c>).
/// The database is copied with SQLite's online backup, so it is consistent even if the source is in use; every other
/// file is copied byte for byte and checked by SHA-256. The source is never changed or removed, and a destination that
/// already holds a library is refused, so an older copy can never replace newer data.
/// </summary>
public static class UserDataMigration
{
    public const string DatabaseFile = "launcher.sqlite";
    public const string RecordFile = "migration.json";

    /// <summary>SQLite companions that belong to the database itself and are not copied as files.</summary>
    private static readonly string[] DatabaseCompanions = ["-wal", "-shm", "-journal"];

    public static DataMigrationReport Migrate(string source, string destination)
    {
        source = Path.GetFullPath(source);
        destination = Path.GetFullPath(destination);
        string sourceDatabase = Path.Combine(source, DatabaseFile);
        if (!File.Exists(sourceDatabase))
            throw new DataMigrationException($"The source folder has no {DatabaseFile}.");
        if (IsSameOrInside(destination, source) || IsSameOrInside(source, destination))
            throw new DataMigrationException("The source and the destination overlap.");
        if (File.Exists(Path.Combine(destination, DatabaseFile)))
            throw new DataMigrationException("The destination already holds a library; it is never overwritten.");
        if (Directory.Exists(destination) && Directory.EnumerateFileSystemEntries(destination).Any())
            throw new DataMigrationException("The destination folder is not empty.");

        var (sourceVersion, sourceRows) = Inspect(sourceDatabase, "source");

        // Everything is written to a sibling staging folder first and moved into place only after every check passed.
        string staging = destination.TrimEnd(Path.DirectorySeparatorChar) + ".incoming-" + Guid.NewGuid().ToString("N")[..8];
        try
        {
            Directory.CreateDirectory(staging);
            using (var from = Open(sourceDatabase, SqliteOpenMode.ReadOnly))
            using (var to = Open(Path.Combine(staging, DatabaseFile), SqliteOpenMode.ReadWriteCreate))
                from.BackupDatabase(to);

            int files = 1;
            long bytes = new FileInfo(Path.Combine(staging, DatabaseFile)).Length;
            foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            {
                string relative = Path.GetRelativePath(source, file);
                if (IsDatabaseFile(relative))
                    continue;
                string target = Path.Combine(staging, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
                File.SetLastWriteTimeUtc(target, File.GetLastWriteTimeUtc(file));
                if (!Hash(file).SequenceEqual(Hash(target)))
                    throw new DataMigrationException($"The copy of {relative} differs from the original.");
                files++;
                bytes += new FileInfo(target).Length;
            }
            foreach (string folder in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
                Directory.CreateDirectory(Path.Combine(staging, Path.GetRelativePath(source, folder)));

            var (copiedVersion, copiedRows) = Inspect(Path.Combine(staging, DatabaseFile), "copy");
            if (copiedVersion != sourceVersion || !copiedRows.OrderBy(pair => pair.Key).SequenceEqual(sourceRows.OrderBy(pair => pair.Key)))
                throw new DataMigrationException("The copied database does not match the source.");

            var report = new DataMigrationReport(source, destination, files, bytes, copiedVersion, copiedRows, DateTimeOffset.Now);
            File.WriteAllText(Path.Combine(staging, RecordFile), JsonSerializer.Serialize(report, new JsonSerializerOptions { WriteIndented = true }));
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(destination))
                Directory.Delete(destination);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Directory.Move(staging, destination);
            return report;
        }
        catch
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
            throw;
        }
    }

    /// <summary>The schema version and the rows of every table, after an integrity check.</summary>
    public static (int Version, IReadOnlyDictionary<string, long> Rows) Inspect(string database, string role = "database")
    {
        using var connection = Open(database, SqliteOpenMode.ReadOnly);
        using (var check = new SqliteCommand("PRAGMA integrity_check;", connection))
        {
            if (check.ExecuteScalar() as string != "ok")
                throw new DataMigrationException($"The {role} database failed its integrity check.");
        }
        int version;
        using (var command = new SqliteCommand("PRAGMA user_version;", connection))
            version = Convert.ToInt32(command.ExecuteScalar());
        var tables = new List<string>();
        using (var command = new SqliteCommand("SELECT name FROM sqlite_master WHERE type = 'table' AND name NOT LIKE 'sqlite_%' ORDER BY name;", connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
                tables.Add(reader.GetString(0));
        }
        var rows = new Dictionary<string, long>();
        foreach (string table in tables)
        {
            using var count = new SqliteCommand($"SELECT COUNT(*) FROM \"{table.Replace("\"", "\"\"")}\";", connection);
            rows[table] = Convert.ToInt64(count.ExecuteScalar());
        }
        return (version, rows);
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Mode = mode, Pooling = false }.ToString());
        connection.Open();
        return connection;
    }

    private static bool IsDatabaseFile(string relative) =>
        relative.Equals(DatabaseFile, StringComparison.OrdinalIgnoreCase)
        || DatabaseCompanions.Any(suffix => relative.Equals(DatabaseFile + suffix, StringComparison.OrdinalIgnoreCase));

    private static bool IsSameOrInside(string path, string folder)
    {
        string root = folder.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        return path.Equals(folder, StringComparison.OrdinalIgnoreCase)
            || (path + Path.DirectorySeparatorChar).StartsWith(root, StringComparison.OrdinalIgnoreCase);
    }

    private static byte[] Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return SHA256.HashData(stream);
    }
}
