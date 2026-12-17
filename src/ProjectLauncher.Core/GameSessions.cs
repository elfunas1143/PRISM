using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>Launch history of one game for one profile. Observed time only counts what was actually seen running.</summary>
public sealed record GamePlayStats(int Launches, int UnmeasuredLaunches, TimeSpan Observed, DateTimeOffset? LastLaunched,
    TimeSpan? LastObserved);

/// <summary>One launch. Duration is null when the game could not be observed running.</summary>
public sealed record SessionRecord(long GameId, string Title, string Platform, DateTimeOffset LaunchedAt, TimeSpan? Duration);

public sealed record PlatformPlayStats(string Platform, int Games, int Launches, int UnmeasuredLaunches, TimeSpan Observed);

/// <summary>R14: one calendar month of play.</summary>
public sealed record MonthlyPlay(int Year, int Month, TimeSpan Observed, int Launches, int UnmeasuredLaunches);

public sealed record GameRanking(long GameId, string Title, string Platform, int Launches, TimeSpan Observed, DateTimeOffset LastLaunched);

public sealed record SessionObservation(DateTimeOffset From, DateTimeOffset Until)
{
    public TimeSpan Duration => Until - From;
}

public sealed class GameSessions
{
    private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(15);
    private readonly LauncherDatabase _database;

    internal GameSessions(LauncherDatabase database) => _database = database;

    public long Begin(long profileId, long gameId, DateTimeOffset launchedAt)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO game_sessions(profile_id, game_id, launched_at, open) VALUES($profile, $game, $launched, 1) RETURNING id;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$launched", launchedAt.ToUnixTimeSeconds());
        return (long)command.ExecuteScalar()!;
    }

    public void Observe(long session, SessionObservation observation)
    {
        if (observation.Until < observation.From)
            throw new ArgumentException("The observation ends before it starts.", nameof(observation));
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            UPDATE game_sessions SET observed_from=min(coalesce(observed_from, $from), $from),
                observed_until=max(coalesce(observed_until, $until), $until)
            WHERE id=$id AND open=1;
            """, connection);
        command.Parameters.AddWithValue("$id", session);
        command.Parameters.AddWithValue("$from", observation.From.ToUnixTimeSeconds());
        command.Parameters.AddWithValue("$until", observation.Until.ToUnixTimeSeconds());
        command.ExecuteNonQuery();
    }

    public void Close(long session)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("UPDATE game_sessions SET open=0 WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", session);
        command.ExecuteNonQuery();
    }

    /// <summary>Closes sessions left open when the launcher stopped, keeping only what was observed.</summary>
    public int CloseInterrupted()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("UPDATE game_sessions SET open=0 WHERE open=1;", connection);
        return command.ExecuteNonQuery();
    }

    public GamePlayStats Get(long profileId, long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT count(*), count(*) - count(observed_from), coalesce(sum(observed_until - observed_from), 0), max(launched_at),
                (SELECT observed_until - observed_from FROM game_sessions
                 WHERE profile_id=$profile AND game_id=$game ORDER BY launched_at DESC, id DESC LIMIT 1)
            FROM game_sessions WHERE profile_id=$profile AND game_id=$game;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        using var reader = command.ExecuteReader();
        reader.Read();
        return new GamePlayStats(reader.GetInt32(0), reader.GetInt32(1), TimeSpan.FromSeconds(reader.GetInt64(2)),
            reader.IsDBNull(3) ? null : DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(3)),
            reader.IsDBNull(4) ? null : TimeSpan.FromSeconds(reader.GetInt64(4)));
    }

    /// <summary>Most recent launches first, for one game or for the whole profile.</summary>
    public IReadOnlyList<SessionRecord> History(long profileId, long? gameId = null, int limit = 50, bool libraryOnly = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT s.game_id, g.title, g.platform, s.launched_at, s.observed_until - s.observed_from
            FROM game_sessions s JOIN games g ON g.id=s.game_id
            LEFT JOIN profile_game_preferences p ON p.game_id=g.id AND p.profile_id=$profile
            WHERE s.profile_id=$profile AND ($game IS NULL OR s.game_id=$game)
              AND ($libraryOnly=0 OR (g.archived=0 AND (coalesce(p.hidden,0)=0 OR EXISTS (SELECT 1 FROM hidden_game_views WHERE profile_id=$profile))))
            ORDER BY s.launched_at DESC, s.id DESC LIMIT $limit;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", (object?)gameId ?? DBNull.Value);
        command.Parameters.AddWithValue("$limit", limit);
        command.Parameters.AddWithValue("$libraryOnly", libraryOnly);
        using var reader = command.ExecuteReader();
        var records = new List<SessionRecord>();
        while (reader.Read())
            records.Add(new SessionRecord(reader.GetInt64(0), reader.GetString(1), reader.GetString(2),
                DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(3)), reader.IsDBNull(4) ? null : TimeSpan.FromSeconds(reader.GetInt64(4))));
        return records;
    }

    /// <summary>
    /// R14: observed time and sessions per calendar month (in <paramref name="zone"/>) for the last <paramref name="months"/>
    /// months up to <paramref name="now"/>, oldest first. A month without sessions is zero; nothing is estimated.
    /// </summary>
    public IReadOnlyList<MonthlyPlay> ByMonth(long profileId, TimeZoneInfo zone, DateTimeOffset now, int months = 12)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(months, 1);
        var current = TimeZoneInfo.ConvertTime(now, zone);
        var first = new DateTime(current.Year, current.Month, 1).AddMonths(1 - months);
        var buckets = Enumerable.Range(0, months).Select(index => first.AddMonths(index))
            .ToDictionary(month => (month.Year, month.Month), _ => (Seconds: 0L, Launches: 0, Unmeasured: 0));
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT launched_at, observed_until - observed_from FROM game_sessions WHERE profile_id=$profile AND launched_at >= $from;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        // A day of margin on each side of the zone offset; the exact month is decided below.
        command.Parameters.AddWithValue("$from", new DateTimeOffset(first, TimeSpan.Zero).AddDays(-1).ToUnixTimeSeconds());
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var local = TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(0)), zone);
            if (!buckets.TryGetValue((local.Year, local.Month), out var bucket))
                continue;
            buckets[(local.Year, local.Month)] = reader.IsDBNull(1)
                ? (bucket.Seconds, bucket.Launches + 1, bucket.Unmeasured + 1)
                : (bucket.Seconds + Math.Max(0, reader.GetInt64(1)), bucket.Launches + 1, bucket.Unmeasured);
        }
        return buckets.Select(pair => new MonthlyPlay(pair.Key.Year, pair.Key.Month, TimeSpan.FromSeconds(pair.Value.Seconds),
            pair.Value.Launches, pair.Value.Unmeasured)).ToArray();
    }

    /// <summary>Observed time inside a period for one library game or all games visible in the profile.</summary>
    public TimeSpan ObservedPlayTime(long profileId, GridPlayTime options, DateTimeOffset now, TimeZoneInfo zone)
    {
        if (options.Specific && options.GameId is null)
            return TimeSpan.Zero;
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT coalesce(sum(max(0, min(s.observed_until, $until)
                - max(s.observed_from, coalesce($since, s.observed_from)))), 0)
            FROM game_sessions s JOIN games g ON g.id=s.game_id
            LEFT JOIN profile_game_preferences p ON p.game_id=g.id AND p.profile_id=$profile
            WHERE s.profile_id=$profile AND ($game IS NULL OR s.game_id=$game)
              AND g.archived=0 AND (coalesce(p.hidden,0)=0 OR EXISTS
                (SELECT 1 FROM hidden_game_views WHERE profile_id=$profile))
              AND s.observed_from < $until AND ($since IS NULL OR s.observed_until > $since);
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", options.Specific ? (object?)options.GameId ?? DBNull.Value : DBNull.Value);
        command.Parameters.AddWithValue("$since", (object?)options.Start(now, zone)?.ToUnixTimeSeconds() ?? DBNull.Value);
        command.Parameters.AddWithValue("$until", now.ToUnixTimeSeconds());
        return TimeSpan.FromSeconds((long)command.ExecuteScalar()!);
    }

    /// <summary>Totals per platform for one profile. Platforms group case-insensitively like the library.</summary>
    public IReadOnlyList<PlatformPlayStats> ByPlatform(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT min(g.platform), count(DISTINCT s.game_id), count(*), count(*) - count(s.observed_from),
                coalesce(sum(s.observed_until - s.observed_from), 0)
            FROM game_sessions s JOIN games g ON g.id=s.game_id
            WHERE s.profile_id=$profile GROUP BY g.platform_key
            ORDER BY sum(s.observed_until - s.observed_from) DESC, count(*) DESC, g.platform_key;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        using var reader = command.ExecuteReader();
        var platforms = new List<PlatformPlayStats>();
        while (reader.Read())
            platforms.Add(new PlatformPlayStats(reader.GetString(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetInt32(3),
                TimeSpan.FromSeconds(reader.GetInt64(4))));
        return platforms;
    }

    /// <summary>Games with the most observed time for one profile, then the most launched.</summary>
    public IReadOnlyList<GameRanking> MostPlayed(long profileId, int limit = 10)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(limit, 1);
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT s.game_id, g.title, g.platform, count(*), coalesce(sum(s.observed_until - s.observed_from), 0), max(s.launched_at)
            FROM game_sessions s JOIN games g ON g.id=s.game_id
            WHERE s.profile_id=$profile GROUP BY s.game_id
            ORDER BY 5 DESC, 4 DESC, 6 DESC, g.title_key LIMIT $limit;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$limit", limit);
        using var reader = command.ExecuteReader();
        var games = new List<GameRanking>();
        while (reader.Read())
            games.Add(new GameRanking(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3),
                TimeSpan.FromSeconds(reader.GetInt64(4)), DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(5))));
        return games;
    }

    /// <summary>
    /// Watches a launched game until it stops, saving the time it was seen running. The started process counts
    /// with its own start and exit times; the watch folder catches games started through a store or a stub launcher.
    /// When nothing is seen within <paramref name="grace"/> the session ends without a duration.
    /// </summary>
    /// <param name="gap">
    /// How long the game may be missing, once seen, before the session ends: games from a store often close a first
    /// process (launcher, redistributables, a restart through the store) and open the real one a while later.
    /// </param>
    public async Task<SessionObservation?> TrackAsync(long session, Process? process, string? watchFolder, TimeSpan grace,
        TimeSpan poll, CancellationToken cancellation = default, TimeProvider? time = null, TimeSpan gap = default)
    {
        time ??= TimeProvider.System;
        DateTimeOffset? first = null;
        DateTimeOffset? last = null;
        DateTimeOffset lastSaved = DateTimeOffset.MinValue;
        DateTimeOffset waitingSince = time.GetUtcNow();
        bool processDone = process is null;
        int misses = 0;
        if (process is not null && StartTime(process) is { } started)
            first = last = started;
        try
        {
            while (true)
            {
                DateTimeOffset now = time.GetUtcNow();
                bool running = false;
                if (!processDone)
                {
                    if (Exited(process!))
                    {
                        processDone = true;
                        waitingSince = now;
                        if (ExitTime(process!) is { } exited && (last is null || exited > last))
                            last = exited;
                    }
                    else
                        running = true;
                }
                if (!running && watchFolder is not null)
                    running = ProcessObserver.AnyWithin(watchFolder);

                if (running)
                {
                    first ??= now;
                    last = now;
                    misses = 0;
                    if (now - lastSaved >= SaveInterval)
                    {
                        Observe(session, new SessionObservation(first.Value, last.Value));
                        lastSaved = now;
                    }
                }
                else if (processDone)
                {
                    // Seen once: two empty checks in a row end the game. Never seen: wait for a store or stub launcher.
                    if (watchFolder is null || (first is not null ? ++misses >= 2 && now - last >= gap : now - waitingSince >= grace))
                        break;
                }

                await Task.Delay(poll, time, cancellation);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally
        {
            if (first is not null && last is not null && last >= first)
                Observe(session, new SessionObservation(first.Value, last.Value));
            Close(session);
        }
        return first is not null && last is not null && last >= first ? new SessionObservation(first.Value, last.Value) : null;
    }

    private static bool Exited(Process process)
    {
        try { return process.HasExited; }
        catch (InvalidOperationException) { return true; }
        catch (System.ComponentModel.Win32Exception) { return true; }
    }

    private static DateTimeOffset? StartTime(Process process)
    {
        try { return new DateTimeOffset(process.StartTime.ToUniversalTime(), TimeSpan.Zero); }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return null;
        }
    }

    private static DateTimeOffset? ExitTime(Process process)
    {
        try { return new DateTimeOffset(process.ExitTime.ToUniversalTime(), TimeSpan.Zero); }
        catch (Exception error) when (error is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return null;
        }
    }
}
