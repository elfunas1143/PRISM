using System.Diagnostics;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>Launch history of one game for one profile. Observed time only counts what was actually seen running.</summary>
public sealed record GamePlayStats(int Launches, int UnmeasuredLaunches, TimeSpan Observed, DateTimeOffset? LastLaunched,
    TimeSpan? LastObserved);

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

    /// <summary>
    /// Watches a launched game until it stops, saving the time it was seen running. The started process counts
    /// with its own start and exit times; the watch folder catches games started through a store or a stub launcher.
    /// When nothing is seen within <paramref name="grace"/> the session ends without a duration.
    /// </summary>
    public async Task<SessionObservation?> TrackAsync(long session, Process? process, string? watchFolder, TimeSpan grace,
        TimeSpan poll, CancellationToken cancellation = default, TimeProvider? time = null)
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
                    if (watchFolder is null || (first is not null ? ++misses >= 2 : now - waitingSince >= grace))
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
