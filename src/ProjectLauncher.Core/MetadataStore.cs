using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum MetadataMode { OnRequest, Automatic, Disabled }
public enum MetadataState { Waiting, Ready, Empty, Unavailable, Approved, Dismissed }
// The ordinal is persisted in the manual field mask. Append new fields without changing existing indices.
public enum MetadataField
{
    OriginalTitle, Description, ReleaseYear, Developer, Publisher, Genre, Platforms,
    ReleaseDate, Franchise, Tags, Players, GameModes, Languages, AgeRatings, InputDevices, Region,
    DistributionFormat, DiscCount, CatalogIds, SystemRequirements, RequiredStorage, TechnicalDetails, ExternalRatings
}

[Flags]
public enum MetadataSources { LocalLibrary = 1, Wikidata = 2, All = LocalLibrary | Wikidata }

public sealed record MetadataPreferences(MetadataMode Mode = MetadataMode.OnRequest,
    MetadataSources Sources = MetadataSources.All, bool PreferLocal = true)
{
    internal void Validate()
    {
        if (!Enum.IsDefined(Mode) || Sources == 0 || (Sources & ~MetadataSources.All) != 0)
            throw new ArgumentException("Invalid metadata preferences.");
    }
}

public sealed record GameDetails(string OriginalTitle = "", string Description = "", string ReleaseYear = "",
    string Developer = "", string Publisher = "", string Genre = "", string Platforms = "",
    string ReleaseDate = "", string Franchise = "", string Tags = "", string Players = "",
    string GameModes = "", string Languages = "", string AgeRatings = "", string InputDevices = "",
    string Region = "", string DistributionFormat = "", string DiscCount = "", string CatalogIds = "",
    string SystemRequirements = "", string RequiredStorage = "", string TechnicalDetails = "", string ExternalRatings = "")
{
    private static readonly int FieldCount = Enum.GetValues<MetadataField>().Length;

    public string[] Values() => [OriginalTitle, Description, ReleaseYear, Developer, Publisher, Genre, Platforms,
        ReleaseDate, Franchise, Tags, Players, GameModes, Languages, AgeRatings, InputDevices, Region,
        DistributionFormat, DiscCount, CatalogIds, SystemRequirements, RequiredStorage, TechnicalDetails, ExternalRatings];

    public static GameDetails FromValues(IReadOnlyList<string> values)
    {
        if (values.Count != FieldCount)
            throw new ArgumentException("Unexpected metadata fields.", nameof(values));
        return new(values[0], values[1], values[2], values[3], values[4], values[5], values[6], values[7], values[8],
            values[9], values[10], values[11], values[12], values[13], values[14], values[15], values[16], values[17],
            values[18], values[19], values[20], values[21], values[22]);
    }

    internal GameDetails Validated()
    {
        string[] values = Values();
        for (int index = 0; index < values.Length; index++)
            values[index] = ValidateValue((MetadataField)index, values[index]);
        return FromValues(values);
    }

    public static int MaxLength(MetadataField field) => field switch
    {
        MetadataField.ReleaseYear => 4,
        MetadataField.ReleaseDate => 10,
        MetadataField.DiscCount => 10,
        _ => 500
    };

    public static string ValidateValue(MetadataField field, string value)
    {
        string trimmed = value.Trim();
        if (trimmed.Length == 0)
            return "";
        bool valid = trimmed.Length <= MaxLength(field) && (field switch
        {
            MetadataField.ReleaseYear => trimmed.Length == 4 && trimmed.All(char.IsAsciiDigit) && trimmed != "0000",
            MetadataField.ReleaseDate => DateOnly.TryParseExact(trimmed, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _),
            MetadataField.DiscCount => int.TryParse(trimmed, NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count > 0,
            _ => true
        });
        return valid ? trimmed : throw new ArgumentException("Invalid game metadata.", nameof(value));
    }
}

public sealed record MetadataCandidate(string SourceId, string Label, GameDetails Details);
public sealed record MetadataReview(string Revision, MetadataState State, IReadOnlyList<MetadataCandidate> Candidates);
public sealed record PendingMetadata(long GameId, string Title, string Platform, string Edition, MetadataReview Review);
public sealed record PendingMetadataPage(IReadOnlyList<PendingMetadata> Games, bool HasMore);
public sealed record MetadataApproval(long GameId, string Revision, string SourceId);
public sealed record MetadataLookup(string Title, LauncherLanguage Language);

public interface IMetadataProvider
{
    Task<IReadOnlyList<MetadataCandidate>> FindAsync(MetadataLookup lookup, CancellationToken cancellation);
}

public sealed class MetadataThrottledException(TimeSpan retry) : Exception("The metadata service requested a delay.")
{
    public TimeSpan RetryAfter { get; } = retry;
}

public sealed class MetadataStore(LauncherDatabase database)
{
    private sealed record Job(long GameId, string Revision, MetadataLookup Lookup, MetadataPreferences Preferences, long RemoteRetryAt);
    private readonly SemaphoreSlim _worker = new(1);

    public MetadataMode Mode
    {
        get
        {
            using var connection = database.Open();
            return ReadMode(connection, null);
        }
        set
        {
            using var connection = database.Open();
            SaveMode(connection, null, value);
        }
    }

    public MetadataPreferences Preferences
    {
        get
        {
            using var connection = database.Open();
            return ReadPreferences(connection);
        }
        set
        {
            using var connection = database.Open();
            SavePreferences(connection, null, value);
        }
    }

    private static MetadataPreferences ReadPreferences(SqliteConnection connection)
    {
        using var command = new SqliteCommand("SELECT mode, sources, prefer_local FROM metadata_preferences WHERE id=1;", connection);
        using var rows = command.ExecuteReader();
        return rows.Read() ? new MetadataPreferences((MetadataMode)rows.GetInt32(0), (MetadataSources)rows.GetInt32(1), rows.GetBoolean(2)) : new();
    }

    internal static void SavePreferences(SqliteConnection connection, SqliteTransaction? transaction, MetadataPreferences value)
    {
        value.Validate();
        using var command = new SqliteCommand("""
            INSERT INTO metadata_preferences(id, mode, sources, prefer_local) VALUES(1, $mode, $sources, $local)
            ON CONFLICT(id) DO UPDATE SET mode=excluded.mode, sources=excluded.sources, prefer_local=excluded.prefer_local;
            """, connection, transaction);
        command.Parameters.AddWithValue("$mode", (int)value.Mode);
        command.Parameters.AddWithValue("$sources", (int)value.Sources);
        command.Parameters.AddWithValue("$local", value.PreferLocal);
        command.ExecuteNonQuery();
    }

    internal static MetadataMode ReadMode(SqliteConnection connection, SqliteTransaction? transaction)
    {
        using var command = new SqliteCommand("SELECT mode FROM metadata_preferences WHERE id=1;", connection, transaction);
        return command.ExecuteScalar() is long value ? (MetadataMode)value : MetadataMode.OnRequest;
    }

    internal static void SaveMode(SqliteConnection connection, SqliteTransaction? transaction, MetadataMode mode)
    {
        if (!Enum.IsDefined(mode))
            throw new ArgumentOutOfRangeException(nameof(mode));
        using var command = new SqliteCommand("""
            INSERT INTO metadata_preferences(id, mode) VALUES(1, $mode) ON CONFLICT(id) DO UPDATE SET mode=excluded.mode;
            """, connection, transaction);
        command.Parameters.AddWithValue("$mode", (int)mode);
        command.ExecuteNonQuery();
    }

    public void Request(long gameId, string title, LauncherLanguage language)
    {
        title = title.Trim();
        if (title.Length is < 1 or > 160 || !Enum.IsDefined(language))
            throw new ArgumentException("Invalid metadata lookup.");
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        if (ReadMode(connection, transaction) == MetadataMode.Disabled)
            throw new InvalidOperationException("Metadata lookup is disabled.");
        Queue(connection, transaction, gameId, title, language, manual: true);
        transaction.Commit();
    }

    internal static void Queue(SqliteConnection connection, SqliteTransaction transaction, long gameId, string title,
        LauncherLanguage language, bool manual)
    {
        using var command = new SqliteCommand("""
            INSERT INTO metadata_requests(game_id, revision, title, language, manual)
            VALUES($game, $revision, $title, $lang, $manual)
            ON CONFLICT(game_id) DO UPDATE SET revision=excluded.revision, title=excluded.title,
                language=excluded.language, manual=excluded.manual, state=0, retry_at=0, proposals=NULL;
            """, connection, transaction);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$revision", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$title", title);
        command.Parameters.AddWithValue("$lang", (int)language);
        command.Parameters.AddWithValue("$manual", manual);
        command.ExecuteNonQuery();
    }

    public MetadataReview? Review(long gameId)
    {
        using var connection = database.Open();
        return Review(connection, null, gameId);
    }

    public PendingMetadataPage ListPendingApprovals(int page = 0)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(page);
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            SELECT g.id, g.title, g.platform, g.edition, m.revision, m.proposals
            FROM metadata_requests m JOIN games g ON g.id=m.game_id
            WHERE m.state=$state ORDER BY g.title_key, g.id LIMIT $limit OFFSET $offset;
            """, connection);
        command.Parameters.AddWithValue("$state", (int)MetadataState.Ready);
        command.Parameters.AddWithValue("$limit", LibraryStore.PageSize + 1);
        command.Parameters.AddWithValue("$offset", (long)page * LibraryStore.PageSize);
        using var reader = command.ExecuteReader();
        var games = new List<PendingMetadata>();
        while (reader.Read())
            games.Add(new PendingMetadata(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                new MetadataReview(reader.GetString(4), MetadataState.Ready, ReadCandidates(reader, 5))));
        bool hasMore = games.Count > LibraryStore.PageSize;
        if (hasMore)
            games.RemoveAt(games.Count - 1);
        return new(games, hasMore);
    }

    public GameDetails GetDetails(long gameId)
    {
        using var connection = database.Open();
        return ReadDetails(connection, null, gameId).Details;
    }

    public void SaveDetails(long gameId, GameDetails details)
    {
        details = details.Validated();
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        var (previous, mask) = ReadDetails(connection, transaction, gameId);
        string[] oldValues = previous.Values();
        string[] newValues = details.Values();
        for (int index = 0; index < newValues.Length; index++)
        {
            if (newValues[index] != oldValues[index])
                mask |= 1 << index;
        }
        WriteDetails(connection, transaction, gameId, details, mask, null);
        transaction.Commit();
    }

    public void EditBatch(IReadOnlyCollection<long> gameIds, MetadataField field, string value)
    {
        var ids = gameIds.ToArray();
        if (ids.Length == 0 || ids.Distinct().Count() != ids.Length)
            throw new ArgumentException("Select a set of games to edit.", nameof(gameIds));
        if (!Enum.IsDefined(field))
            throw new ArgumentOutOfRangeException(nameof(field));
        int index = (int)field;
        string next = GameDetails.ValidateValue(field, value);

        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        foreach (long id in ids)
        {
            var (details, mask) = ReadDetails(connection, transaction, id);
            var fields = details.Values();
            fields[index] = next;
            WriteDetails(connection, transaction, id, GameDetails.FromValues(fields), mask | (1 << index), null);
        }
        transaction.Commit();
    }

    public bool Accept(long gameId, string revision, string source) => AcceptBatch([new(gameId, revision, source)]);

    public bool AcceptBatch(IReadOnlyCollection<MetadataApproval> approvals)
    {
        var items = approvals.ToArray();
        if (items.Length == 0 || items.Select(item => item.GameId).Distinct().Count() != items.Length)
            throw new ArgumentException("The batch must select one candidate for each included game.", nameof(approvals));
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction(deferred: false);
        foreach (var item in items)
        {
            if (!Accept(connection, transaction, item))
                return false;
        }
        transaction.Commit();
        return true;
    }

    private static bool Accept(SqliteConnection connection, SqliteTransaction transaction, MetadataApproval approval)
    {
        var (gameId, revision, source) = approval;
        var review = Review(connection, transaction, gameId);
        if (review is not { State: MetadataState.Ready } || review.Revision != revision)
            return false;
        MetadataCandidate? chosen = review.Candidates.SingleOrDefault(candidate => candidate.SourceId == source);
        if (chosen is null)
            return false;

        var (existing, mask) = ReadDetails(connection, transaction, gameId);
        string[] merged = existing.Values();
        string[] proposed = chosen.Details.Validated().Values();
        for (int index = 0; index < proposed.Length; index++)
        {
            if (merged[index].Length == 0 && (mask & (1 << index)) == 0)
                merged[index] = proposed[index];
        }
        WriteDetails(connection, transaction, gameId, GameDetails.FromValues(merged), mask, source);
        MetadataCandidate[] remaining = review.Candidates.Where(candidate => candidate.SourceId != source).ToArray();
        if (remaining.Length == 0)
            ChangeState(connection, transaction, gameId, revision, MetadataState.Approved);
        else
        {
            using var command = new SqliteCommand("""
                UPDATE metadata_requests SET revision=$revision, proposals=$proposals WHERE game_id=$game;
                """, connection, transaction);
            command.Parameters.AddWithValue("$revision", Guid.NewGuid().ToString("N"));
            command.Parameters.AddWithValue("$proposals", JsonSerializer.Serialize(remaining));
            command.Parameters.AddWithValue("$game", gameId);
            command.ExecuteNonQuery();
        }
        return true;
    }

    public void Dismiss(long gameId, string revision)
    {
        using var connection = database.Open();
        ChangeState(connection, null, gameId, revision, MetadataState.Dismissed, requireReady: true);
    }

    public async Task RunNextAsync(IMetadataProvider provider, TimeProvider? clock = null, CancellationToken cancellation = default)
    {
        if (!await _worker.WaitAsync(0, cancellation).ConfigureAwait(false))
            return;
        try
        {
            clock ??= TimeProvider.System;
            DateTimeOffset now = clock.GetUtcNow();
            Job? job = NextJob(now);
            if (job is null)
                return;

            var local = job.Preferences.Sources.HasFlag(MetadataSources.LocalLibrary) ? FindLocal(job) : [];
            if (!job.Preferences.Sources.HasFlag(MetadataSources.Wikidata))
            {
                SaveProposals(job, local);
                return;
            }
            if (job.RemoteRetryAt > now.ToUnixTimeSeconds())
            {
                if (local.Count == 0)
                    WriteResults(job, MetadataState.Waiting, job.RemoteRetryAt, null);
                else
                    SaveProposals(job, local);
                return;
            }

            try
            {
                IReadOnlyList<MetadataCandidate> matches = await provider.FindAsync(job.Lookup, cancellation).ConfigureAwait(false);
                SaveProposals(job, job.Preferences.PreferLocal ? local.Concat(matches) : matches.Concat(local));
            }
            catch (MetadataThrottledException delay)
            {
                WaitForProvider(job, local, (now + delay.RetryAfter).ToUnixTimeSeconds());
            }
            catch (HttpRequestException error) when (error.StatusCode is >= System.Net.HttpStatusCode.BadRequest and < System.Net.HttpStatusCode.InternalServerError
                and not System.Net.HttpStatusCode.RequestTimeout and not System.Net.HttpStatusCode.TooManyRequests)
            {
                if (local.Count == 0)
                    WriteResults(job, MetadataState.Unavailable, 0, null);
                else
                    SaveProposals(job, local);
            }
            catch (Exception error) when (error is HttpRequestException or IOException or JsonException or KeyNotFoundException or InvalidOperationException
                || (error is OperationCanceledException && !cancellation.IsCancellationRequested))
            {
                WaitForProvider(job, local, now.AddMinutes(1).ToUnixTimeSeconds());
            }
        }
        finally { _worker.Release(); }
    }

    private Job? NextJob(DateTimeOffset now)
    {
        using var connection = database.Open();
        var preferences = ReadPreferences(connection);
        if (preferences.Mode == MetadataMode.Disabled)
            return null;

        using var cooldown = new SqliteCommand("SELECT retry_at FROM metadata_preferences WHERE id=1;", connection);
        long limit = cooldown.ExecuteScalar() is long retry ? retry : 0;
        if (preferences.Sources == MetadataSources.Wikidata && limit > now.ToUnixTimeSeconds())
            return null;

        using var command = new SqliteCommand("""
            SELECT game_id, revision, title, language FROM metadata_requests
            WHERE state=0 AND retry_at<=$now AND (manual=1 OR $auto=1) ORDER BY manual DESC, game_id LIMIT 1;
            """, connection);
        command.Parameters.AddWithValue("$now", now.ToUnixTimeSeconds());
        command.Parameters.AddWithValue("$auto", preferences.Mode == MetadataMode.Automatic);
        using var rows = command.ExecuteReader();
        return rows.Read() ? new Job(rows.GetInt64(0), rows.GetString(1),
            new MetadataLookup(rows.GetString(2), (LauncherLanguage)rows.GetInt32(3)), preferences, limit) : null;
    }

    private List<MetadataCandidate> FindLocal(Job job)
    {
        using var connection = database.Open();
        using var command = new SqliteCommand("""
            SELECT g.id, g.title, g.platform, g.edition, m.details
            FROM games g JOIN game_metadata m ON m.game_id=g.id
            WHERE g.id!=$game AND g.title_key=$title
            ORDER BY g.id LIMIT 12;
            """, connection);
        command.Parameters.AddWithValue("$game", job.GameId);
        command.Parameters.AddWithValue("$title", job.Lookup.Title.Normalize().ToUpperInvariant());
        using var rows = command.ExecuteReader();
        var candidates = new List<MetadataCandidate>();
        while (rows.Read() && candidates.Count < 5)
        {
            var details = JsonSerializer.Deserialize<GameDetails>(rows.GetString(4));
            if (details is null || !details.Values().Any(value => value.Length > 0))
                continue;
            string edition = rows.GetString(3);
            string label = $"{rows.GetString(1)} · {rows.GetString(2)}";
            if (edition.Length > 0)
                label += $" · {edition}";
            candidates.Add(new MetadataCandidate($"library:{rows.GetInt64(0)}", label, details));
        }
        return candidates;
    }

    private void SaveProposals(Job job, IEnumerable<MetadataCandidate> candidates)
    {
        var results = candidates.DistinctBy(candidate => candidate.SourceId).Take(10).ToArray();
        WriteResults(job, results.Length == 0 ? MetadataState.Empty : MetadataState.Ready, 0, JsonSerializer.Serialize(results));
    }

    private void WaitForProvider(Job job, IReadOnlyList<MetadataCandidate> local, long retry) =>
        WriteResults(job, local.Count == 0 ? MetadataState.Waiting : MetadataState.Ready, retry,
            local.Count == 0 ? null : JsonSerializer.Serialize(local), pauseProvider: true);

    private void WriteResults(Job job, MetadataState state, long retry, string? proposals, bool pauseProvider = false)
    {
        using var connection = database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand("""
            UPDATE metadata_requests SET state=$state, retry_at=$retry, proposals=$proposals
            WHERE game_id=$game AND revision=$revision AND state=0;
            """, connection, transaction);
        command.Parameters.AddWithValue("$game", job.GameId);
        command.Parameters.AddWithValue("$revision", job.Revision);
        command.Parameters.AddWithValue("$state", (int)state);
        command.Parameters.AddWithValue("$retry", retry);
        command.Parameters.AddWithValue("$proposals", (object?)proposals ?? DBNull.Value);
        command.ExecuteNonQuery();
        if (pauseProvider)
        {
            using var pause = new SqliteCommand("""
                INSERT INTO metadata_preferences(id, mode, retry_at) VALUES(1, 0, $retry)
                ON CONFLICT(id) DO UPDATE SET retry_at=max(metadata_preferences.retry_at, excluded.retry_at);
                """, connection, transaction);
            pause.Parameters.AddWithValue("$retry", retry);
            pause.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    private static void ChangeState(SqliteConnection connection, SqliteTransaction? transaction, long gameId, string revision,
        MetadataState state, bool requireReady = false)
    {
        using var command = new SqliteCommand("""
            UPDATE metadata_requests SET state=$state, proposals=NULL WHERE game_id=$game AND revision=$revision AND ($ready=0 OR state=1);
            """, connection, transaction);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$revision", revision);
        command.Parameters.AddWithValue("$state", (int)state);
        command.Parameters.AddWithValue("$ready", requireReady);
        command.ExecuteNonQuery();
    }

    private static MetadataReview? Review(SqliteConnection connection, SqliteTransaction? transaction, long gameId)
    {
        using var command = new SqliteCommand("SELECT revision, state, proposals FROM metadata_requests WHERE game_id=$game;", connection, transaction);
        command.Parameters.AddWithValue("$game", gameId);
        using var rows = command.ExecuteReader();
        return rows.Read() ? new MetadataReview(rows.GetString(0), (MetadataState)rows.GetInt32(1),
            ReadCandidates(rows, 2)) : null;
    }

    private static MetadataCandidate[] ReadCandidates(SqliteDataReader row, int column) =>
        row.IsDBNull(column) ? [] : JsonSerializer.Deserialize<MetadataCandidate[]>(row.GetString(column)) ?? [];

    private static (GameDetails Details, int Mask) ReadDetails(SqliteConnection connection, SqliteTransaction? transaction, long gameId)
    {
        using var command = new SqliteCommand("SELECT details, manual_fields FROM game_metadata WHERE game_id=$game;", connection, transaction);
        command.Parameters.AddWithValue("$game", gameId);
        using var rows = command.ExecuteReader();
        return rows.Read() ? (JsonSerializer.Deserialize<GameDetails>(rows.GetString(0)) ?? new GameDetails(), rows.GetInt32(1)) : (new(), 0);
    }

    private static void WriteDetails(SqliteConnection connection, SqliteTransaction transaction, long gameId, GameDetails details, int mask, string? source)
    {
        using var command = new SqliteCommand("""
            INSERT INTO game_metadata VALUES($game, $details, $mask, $source)
            ON CONFLICT(game_id) DO UPDATE SET details=excluded.details, manual_fields=excluded.manual_fields,
                match_source=coalesce(excluded.match_source, game_metadata.match_source);
            """, connection, transaction);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$details", JsonSerializer.Serialize(details));
        command.Parameters.AddWithValue("$mask", mask);
        command.Parameters.AddWithValue("$source", (object?)source ?? DBNull.Value);
        command.ExecuteNonQuery();
    }
}
