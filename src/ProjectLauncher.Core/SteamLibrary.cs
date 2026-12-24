using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace ProjectLauncher.Core;

public sealed record SteamScanSettings(string ClientFolder, bool AutoRefresh);
public sealed record SteamImportResult(SteamScan Scan, int Added, int Known);

public sealed class SteamLibrary(LauncherDatabase database)
{
    private readonly object _refreshLock = new();

    public static string? FindClientFolder()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        using var user = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        using var machine = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
        string?[] candidates = [user?.GetValue("SteamPath") as string, machine?.GetValue("InstallPath") as string,
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam")];
        return candidates.FirstOrDefault(path => path is not null && SteamScanner.IsLocalPath(path) && Directory.Exists(Path.Combine(path, "steamapps")));
    }

    public SteamScanSettings? GetSettings()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT client_path, auto_refresh FROM steam_scan_settings WHERE id=1;", connection);
        using var rows = command.ExecuteReader();
        return rows.Read() ? new SteamScanSettings(rows.GetString(0), rows.GetBoolean(1)) : null;
    }

    public void DisableAutoRefresh()
    {
        lock (_refreshLock)
        {
            using var connection = database.Open();
            using var command = new SqliteCommand("UPDATE steam_scan_settings SET auto_refresh=0 WHERE id=1;", connection);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>The Steam games the library already knows, by their id.</summary>
    public IReadOnlySet<uint> KnownGames()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT app_id FROM steam_installations;", connection);
        using var rows = command.ExecuteReader();
        var known = new HashSet<uint>();
        while (rows.Read())
            known.Add((uint)rows.GetInt64(0));
        return known;
    }

    /// <param name="only">The new games to add; null adds every one found.</param>
    public SteamImportResult Import(string clientFolder, bool autoRefresh, IReadOnlySet<uint>? only = null)
    {
        lock (_refreshLock)
        {
            var scan = SteamScanner.Scan(clientFolder);
            return Apply(scan, autoRefresh, only: only);
        }
    }

    public bool RefreshIfEnabled()
    {
        lock (_refreshLock)
        {
            if (GetSettings() is not { AutoRefresh: true } settings)
                return false;
            Apply(SteamScanner.Scan(settings.ClientFolder), autoRefresh: null);
            return true;
        }
    }

    public void CheckKnownInstallations()
    {
        lock (_refreshLock)
            if (GetSettings() is { } settings)
                Apply(SteamScanner.Scan(settings.ClientFolder), autoRefresh: null, onlyKnown: true);
    }

    public SteamScan Detect(string folder) => FilterExcluded(SteamScanner.Scan(folder), database.Library.Exclusions());

    private static SteamScan FilterExcluded(SteamScan scan, IEnumerable<GameExclusion> exclusions)
    {
        var excluded = exclusions.Where(game => game.Source == GameSource.Steam).Select(game => game.Identity).ToHashSet(StringComparer.Ordinal);
        return scan with { Games = scan.Games.Where(game => !excluded.Contains(game.AppId.ToString(CultureInfo.InvariantCulture))).ToArray() };
    }

    private SteamImportResult Apply(SteamScan scan, bool? autoRefresh, bool onlyKnown = false, IReadOnlySet<uint>? only = null)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        scan = FilterExcluded(scan, LibraryStore.ReadExclusions(connection, transaction));
        var profile = MetadataStore.ReadMode(connection, transaction) == MetadataMode.Automatic
            ? ProfileStore.GetActiveProfile(connection, transaction) : null;
        var previous = new Dictionary<uint, string?>();
        using (var command = new SqliteCommand("SELECT app_id, install_path FROM steam_installations;", connection, transaction))
        using (var rows = command.ExecuteReader())
        {
            while (rows.Read())
                previous.Add((uint)rows.GetInt64(0), rows.IsDBNull(1) ? null : rows.GetString(1));
        }

        // Steam shares the central catalog; its extension table carries the store identity and live path.
        using var create = new SqliteCommand("""
            INSERT INTO games(source,location,location_key,title,title_key,platform,platform_key,edition,edition_key)
            VALUES(3,$reference,$reference,$title,$titleKey,'Windows','WINDOWS','','') RETURNING id;
            """, connection, transaction);
        var reference = create.Parameters.Add("$reference", SqliteType.Text);
        var title = create.Parameters.Add("$title", SqliteType.Text);
        var titleKey = create.Parameters.Add("$titleKey", SqliteType.Text);
        using var link = new SqliteCommand("INSERT INTO steam_installations(game_id,app_id,install_path) VALUES($game,$app,$path);", connection, transaction);
        var linkGame = link.Parameters.Add("$game", SqliteType.Integer);
        var linkId = link.Parameters.Add("$app", SqliteType.Integer);
        var linkPath = link.Parameters.Add("$path", SqliteType.Text);
        using var update = new SqliteCommand("UPDATE steam_installations SET install_path=$path WHERE app_id=$app;", connection, transaction);
        var updateId = update.Parameters.Add("$app", SqliteType.Integer);
        var updatePath = update.Parameters.Add("$path", SqliteType.Text);
        int added = 0, skipped = 0;
        foreach (var game in scan.Games)
        {
            if (previous.Remove(game.AppId, out string? priorPath))
            {
                if (!string.Equals(priorPath, game.Folder, StringComparison.OrdinalIgnoreCase))
                    UpdatePath(game.AppId, game.Folder);
                continue;
            }
            if (onlyKnown || only is not null && !only.Contains(game.AppId))
            {
                skipped++;
                continue;
            }
            string normalizedTitle = LibraryStore.Shorten(game.Title);
            reference.Value = "steam://rungameid/" + game.AppId.ToString(CultureInfo.InvariantCulture);
            title.Value = normalizedTitle;
            titleKey.Value = LibraryStore.Fold(normalizedTitle);
            long id = (long)create.ExecuteScalar()!;
            linkGame.Value = id;
            linkId.Value = (long)game.AppId;
            linkPath.Value = game.Folder;
            link.ExecuteNonQuery();
            if (profile is not null)
                MetadataStore.Queue(connection, transaction, id, normalizedTitle, profile.Settings.Language, manual: false);
            added++;
        }
        if (scan.Complete)
            foreach (var item in previous.Where(item => item.Value is not null))
                UpdatePath(item.Key, null);

        if (autoRefresh.HasValue)
        {
            using var settings = new SqliteCommand("""
                INSERT INTO steam_scan_settings(id,client_path,auto_refresh) VALUES(1,$folder,$auto)
                ON CONFLICT(id) DO UPDATE SET client_path=excluded.client_path, auto_refresh=excluded.auto_refresh;
                """, connection, transaction);
            settings.Parameters.AddWithValue("$folder", scan.ClientFolder);
            settings.Parameters.AddWithValue("$auto", autoRefresh.Value);
            settings.ExecuteNonQuery();
        }
        transaction.Commit();
        return new SteamImportResult(scan, added, scan.Games.Count - added - skipped);

        void UpdatePath(uint app, string? path)
        {
            updateId.Value = (long)app;
            updatePath.Value = (object?)path ?? DBNull.Value;
            update.ExecuteNonQuery();
        }
    }
}
