using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed record EpicScanSettings(string ManifestsFolder, bool AutoRefresh);
public sealed record EpicImportResult(EpicScan Scan, int Added, int Known);
public sealed class EpicScanChangedException : InvalidOperationException;

public sealed class EpicLibrary(LauncherDatabase database)
{
    private readonly object _refreshLock = new();

    public EpicScanSettings? GetSettings()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT manifests_folder, auto_refresh FROM epic_scan_settings WHERE id=1;", connection);
        using var rows = command.ExecuteReader();
        return rows.Read() ? new EpicScanSettings(rows.GetString(0), rows.GetBoolean(1)) : null;
    }

    public void DisableAutoRefresh()
    {
        lock (_refreshLock)
        {
            using var connection = database.Open();
            using var command = new SqliteCommand("UPDATE epic_scan_settings SET auto_refresh=0 WHERE id=1;", connection);
            command.ExecuteNonQuery();
        }
    }

    /// <summary>The Epic Games the library already knows, by their product.</summary>
    public IReadOnlySet<string> KnownGames()
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("SELECT product_key FROM epic_installations;", connection);
        using var rows = command.ExecuteReader();
        var known = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (rows.Read())
            known.Add(rows.GetString(0));
        return known;
    }

    /// <param name="only">The new games to add; null adds every one found.</param>
    public EpicImportResult Import(EpicScan reviewed, bool autoRefresh, IReadOnlySet<string>? only = null)
    {
        lock (_refreshLock)
        {
            var scan = Detect(reviewed.ManifestsFolder);
            var visibleReview = FilterExcluded(reviewed, database.Library.Exclusions());
            if (reviewed.Complete != scan.Complete || !visibleReview.Games.SequenceEqual(scan.Games))
                throw new EpicScanChangedException();
            return Apply(scan, autoRefresh, only: only);
        }
    }

    public bool RefreshIfEnabled()
    {
        lock (_refreshLock)
        {
            if (GetSettings() is not { AutoRefresh: true } settings)
                return false;
            Apply(EpicScanner.Scan(settings.ManifestsFolder), autoRefresh: null);
            return true;
        }
    }

    public void CheckKnownInstallations()
    {
        lock (_refreshLock)
            if (GetSettings() is { } settings)
                Apply(EpicScanner.Scan(settings.ManifestsFolder), autoRefresh: null, onlyKnown: true);
    }

    public EpicScan Detect(string folder) => FilterExcluded(EpicScanner.Scan(folder), database.Library.Exclusions());

    private static EpicScan FilterExcluded(EpicScan scan, IEnumerable<GameExclusion> exclusions)
    {
        var excluded = exclusions.Where(game => game.Source == GameSource.Epic).Select(game => game.Identity).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return scan with { Games = scan.Games.Where(game => !excluded.Contains(game.ProductKey)).ToArray() };
    }

    private EpicImportResult Apply(EpicScan scan, bool? autoRefresh, bool onlyKnown = false, IReadOnlySet<string>? only = null)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        scan = FilterExcluded(scan, LibraryStore.ReadExclusions(connection, transaction));
        var profile = MetadataStore.ReadMode(connection, transaction) == MetadataMode.Automatic
            ? ProfileStore.GetActiveProfile(connection, transaction) : null;
        var previous = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        using (var known = new SqliteCommand("SELECT product_key, install_path FROM epic_installations;", connection, transaction))
        using (var rows = known.ExecuteReader())
            while (rows.Read())
                previous.Add(rows.GetString(0), rows.IsDBNull(1) ? null : rows.GetString(1));

        using var create = new SqliteCommand("""
            INSERT INTO games(source,location,location_key,title,title_key,platform,platform_key,edition,edition_key)
            VALUES(3,$location,$key,$title,$titleKey,'Windows','WINDOWS','','') RETURNING id;
            """, connection, transaction);
        var location = create.Parameters.Add("$location", SqliteType.Text);
        var locationKey = create.Parameters.Add("$key", SqliteType.Text);
        var title = create.Parameters.Add("$title", SqliteType.Text);
        var titleKey = create.Parameters.Add("$titleKey", SqliteType.Text);
        using var link = new SqliteCommand("INSERT INTO epic_installations(game_id,product_key,install_path) VALUES($game,$product,$path);", connection, transaction);
        var linkGame = link.Parameters.Add("$game", SqliteType.Integer);
        var linkProduct = link.Parameters.Add("$product", SqliteType.Text);
        var linkPath = link.Parameters.Add("$path", SqliteType.Text);
        using var update = new SqliteCommand("UPDATE epic_installations SET install_path=$path WHERE product_key=$product;", connection, transaction);
        var updateProduct = update.Parameters.Add("$product", SqliteType.Text);
        var updatePath = update.Parameters.Add("$path", SqliteType.Text);
        int added = 0, skipped = 0;
        foreach (var game in scan.Games)
        {
            if (previous.Remove(game.ProductKey, out string? previousPath))
            {
                if (!string.Equals(previousPath, game.Folder, StringComparison.OrdinalIgnoreCase))
                    UpdatePath(game.ProductKey, game.Folder);
                continue;
            }
            if (onlyKnown || only is not null && !only.Contains(game.ProductKey))
            {
                skipped++;
                continue;
            }
            string reference = "epic:" + game.ProductKey;
            location.Value = reference;
            locationKey.Value = reference.ToUpperInvariant();
            title.Value = game.Title;
            titleKey.Value = LibraryStore.Fold(game.Title);
            long id = (long)create.ExecuteScalar()!;
            linkGame.Value = id;
            linkProduct.Value = game.ProductKey;
            linkPath.Value = game.Folder;
            link.ExecuteNonQuery();
            if (profile is not null)
                MetadataStore.Queue(connection, transaction, id, game.Title, profile.Settings.Language, manual: false);
            added++;
        }
        if (scan.Complete)
            foreach (var (product, path) in previous)
                if (path is not null)
                    UpdatePath(product, null);

        if (autoRefresh is { } enabled)
        {
            using var settings = new SqliteCommand("""
                INSERT INTO epic_scan_settings(id,manifests_folder,auto_refresh) VALUES(1,$folder,$auto)
                ON CONFLICT(id) DO UPDATE SET manifests_folder=excluded.manifests_folder, auto_refresh=excluded.auto_refresh;
                """, connection, transaction);
            settings.Parameters.AddWithValue("$folder", scan.ManifestsFolder);
            settings.Parameters.AddWithValue("$auto", enabled);
            settings.ExecuteNonQuery();
        }
        transaction.Commit();
        return new EpicImportResult(scan, added, scan.Games.Count - added - skipped);

        void UpdatePath(string product, string? path)
        {
            updateProduct.Value = product;
            updatePath.Value = (object?)path ?? DBNull.Value;
            update.ExecuteNonQuery();
        }
    }
}
