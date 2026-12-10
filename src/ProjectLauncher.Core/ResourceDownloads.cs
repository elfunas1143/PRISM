using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public sealed record ResourceDownloadItem(string Id, ResourceKind Kind, string Game, string Name, string Host,
    bool Ready, bool Failed, bool Allowed, int Attempts, long ReceivedBytes, long? TotalBytes);

public sealed class ResourceDownloads
{
    private sealed record Job(string Id, long Profile, long Game, ResourceKind Kind, string Uri, string Name, string? Etag,
        int Attempts, long RetryAt, bool Ready, bool Failed, long? TotalBytes, string Title, string? CommonsPage, string? CommonsSha1);

    private readonly LauncherDatabase _database;
    private readonly string _cache;
    private readonly string _partials;

    internal ResourceDownloads(LauncherDatabase database)
    {
        _database = database;
        _cache = Path.Combine(Path.GetDirectoryName(database.FilePath)!, "cache");
        _partials = Path.Combine(_cache, "downloads");
    }

    public bool Enqueue(long profile, long game, ResourceKind kind, string link, string name, bool ready) =>
        EnqueueCore(profile, game, kind, link, name, ready, null);

    public bool EnqueueCommons(long profile, long game, ResourceKind kind, CommonsArtworkCandidate candidate, bool ready)
    {
        if (kind is not (ResourceKind.Icon or ResourceKind.Logo or ResourceKind.Card or ResourceKind.Background
            or ResourceKind.Screenshot or ResourceKind.FrontCover or ResourceKind.BackCover or ResourceKind.Spine
            or ResourceKind.Interior or ResourceKind.FullCover or ResourceKind.Disc or ResourceKind.Booklet)
            || candidate.Extension is not (".png" or ".jpg" or ".webp")
            || !CommonsArtwork.IsMediaUrl(candidate.Download) || !CommonsArtwork.IsFilePage(candidate.Page)
            || !CommonsArtwork.IsSha1(candidate.Sha1) || candidate.Bytes is <= 0 or > ResourceStore.MaxPresentationImageBytes)
            throw new ArgumentException("Invalid Commons artwork.", nameof(candidate));
        return EnqueueCore(profile, game, kind, candidate.Download.AbsoluteUri, "commons-" + candidate.Sha1[..12] + candidate.Extension,
            ready, candidate);
    }

    private bool EnqueueCore(long profile, long game, ResourceKind kind, string link, string name, bool ready,
        CommonsArtworkCandidate? commons)
    {
        name = name.Trim();
        if (!Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps || uri.UserInfo.Length > 0 || uri.Host.Length == 0)
            throw new ArgumentException("An HTTPS resource link without credentials is required.", nameof(link));
        if (!ResourceStore.AcceptsFileName(kind, name))
            throw new ArgumentException("The file name must match the resource type.", nameof(name));

        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO resource_downloads(id, profile_id, game_id, kind, url, name, ready, total_bytes, commons_page, commons_sha1)
            VALUES($id, $profile, $game, $kind, $url, $name, $ready, $bytes, $page, $sha1)
            ON CONFLICT(profile_id, game_id, kind, url) DO NOTHING;
            """, connection);
        command.Parameters.AddWithValue("$id", Guid.NewGuid().ToString("N"));
        command.Parameters.AddWithValue("$profile", profile);
        command.Parameters.AddWithValue("$game", game);
        command.Parameters.AddWithValue("$kind", (int)kind);
        command.Parameters.AddWithValue("$url", new UriBuilder(uri) { Fragment = "" }.Uri.AbsoluteUri);
        command.Parameters.AddWithValue("$name", name);
        command.Parameters.AddWithValue("$ready", ready);
        command.Parameters.AddWithValue("$bytes", (object?)commons?.Bytes ?? DBNull.Value);
        command.Parameters.AddWithValue("$page", (object?)commons?.Page.AbsoluteUri ?? DBNull.Value);
        command.Parameters.AddWithValue("$sha1", (object?)commons?.Sha1 ?? DBNull.Value);
        return command.ExecuteNonQuery() == 1;
    }

    public IReadOnlyList<ResourceDownloadItem> List(LauncherProfile profile)
    {
        return Read(profile.Id).Select(job => new ResourceDownloadItem(job.Id, job.Kind, job.Title, job.Name,
            new Uri(job.Uri).IdnHost, job.Ready, job.Failed, Allows(profile, job.Kind), job.Attempts,
            PartialLength(job.Id), job.TotalBytes)).ToArray();
    }

    public void RequestNow(long profile, string id) =>
        UpdateByProfile(profile, id, "UPDATE resource_downloads SET ready=1, failed=0, attempts=0, retry_at=0 WHERE profile_id=$profile AND id=$id;");

    public void Remove(long profile, string id) =>
        UpdateByProfile(profile, id, "DELETE FROM resource_downloads WHERE profile_id=$profile AND id=$id;");

    public async Task RunBatchAsync(HttpClient client, TimeProvider? clock = null, CancellationToken cancellation = default,
        HttpClient? commonsClient = null)
    {
        LauncherProfile? profile = _database.Profiles.GetActiveProfile();
        // Avoid writing the cache or taking a write lease while the queue is empty.
        if (!Directory.Exists(_partials) && (profile is null || Read(profile.Id).Count == 0))
            return;

        VerifyDirectory(_cache);
        VerifyDirectory(_partials);
        Directory.CreateDirectory(_partials);
        using var worker = TryLock();
        if (worker is null)
            return;

        SweepUnusedPartials();
        if (profile is null)
            return;
        clock ??= TimeProvider.System;
        long now = clock.GetUtcNow().ToUnixTimeSeconds();
        var jobs = Read(profile.Id).Where(job => !job.Failed && job.RetryAt <= now && Allows(profile, job.Kind)
            && (job.Ready || profile.Settings.Resources.Mode == ResourceDownloadMode.Prefetch)).Take(3).ToArray();
        await Task.WhenAll(jobs.Select(job => ProcessAsync(job.CommonsSha1 is null ? client : commonsClient ?? client,
            job, clock, cancellation))).ConfigureAwait(false);
    }

    private async Task ProcessAsync(HttpClient client, Job job, TimeProvider clock, CancellationToken cancellation)
    {
        string part = PartialPath(job.Id);
        try
        {
            if (!await DownloadAsync(client, job, part, clock, cancellation).ConfigureAwait(false))
                return;
            cancellation.ThrowIfCancellationRequested();
            if (Finish(job, part))
                File.Delete(part);
        }
        catch (OperationCanceledException) when (!cancellation.IsCancellationRequested)
        {
            Retry(job, clock);
        }
        catch (HttpRequestException)
        {
            Retry(job, clock);
        }
        catch (InvalidDataException)
        {
            File.Delete(part);
            SetTransfer(job.Id, null, null);
            Fail(job);
        }
        catch (IOException)
        {
            Retry(job, clock);
        }
        catch (UnauthorizedAccessException)
        {
            Fail(job);
        }
    }

    private async Task<bool> DownloadAsync(HttpClient client, Job job, string part, TimeProvider clock, CancellationToken cancellation)
    {
        long offset = PartialLength(job.Id);
        bool canResume = offset > 0 && EntityTagHeaderValue.TryParse(job.Etag, out var resumeTag) && !resumeTag.IsWeak;
        using var request = new HttpRequestMessage(HttpMethod.Get, job.Uri);
        if (canResume)
        {
            request.Headers.Range = new RangeHeaderValue(offset, null);
            request.Headers.IfRange = new RangeConditionHeaderValue(EntityTagHeaderValue.Parse(job.Etag!));
        }
        request.Headers.AcceptEncoding.ParseAdd("identity");
        if (job.CommonsSha1 is not null)
            request.Headers.UserAgent.ParseAdd(CommonsArtwork.UserAgent);
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
        if (response.RequestMessage?.RequestUri is { Scheme: not "https" })
            throw new InvalidDataException("The response was not served over HTTPS.");
        if (job.CommonsSha1 is not null && response.RequestMessage?.RequestUri is { } origin && !CommonsArtwork.IsMediaUrl(origin))
            throw new InvalidDataException("Unexpected Commons media host.");
        if ((int)response.StatusCode is 408 or 429 or >= 500)
        {
            Retry(job, clock, response.Headers.RetryAfter);
            return false;
        }

        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable && canResume)
        {
            File.Delete(part);
            SetTransfer(job.Id, null, null);
            Retry(job, clock);
            return false;
        }
        if (response.StatusCode is not (HttpStatusCode.OK or HttpStatusCode.PartialContent)
            || response.Content.Headers.ContentType?.MediaType is "text/html" or "application/xhtml+xml"
            || response.Content.Headers.ContentEncoding.Any(value => !value.Equals("identity", StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Unexpected download response.");

        bool append = response.StatusCode == HttpStatusCode.PartialContent;
        var range = response.Content.Headers.ContentRange;
        var tag = response.Headers.ETag;
        if (append && (!canResume || range?.Unit != "bytes" || range.From != offset
            || range.To is not long last || range.Length is not long total || last < offset || last >= total
            || tag is null || tag.IsWeak || tag.ToString() != job.Etag))
            throw new InvalidDataException("Unexpected HTTP range response.");

        long? size = append ? range!.Length : response.Content.Headers.ContentLength;
        long? expected = append ? range!.To!.Value - offset + 1 : size;
        if (size == 0 || job.CommonsSha1 is not null && size > ResourceStore.MaxPresentationImageBytes)
            throw new InvalidDataException("Empty remote resource.");

        VerifyPartial(part);
        using var output = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.Read, 65536, useAsync: true);
        SetTransfer(job.Id, tag is { IsWeak: false } ? tag.ToString() : null, size);
        if (size.HasValue)
            EnsureFreeSpace(size.Value - output.Length);
        using var input = await response.Content.ReadAsStreamAsync(cancellation).ConfigureAwait(false);
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var buffer = new byte[65536];
        long received = 0;
        while (true)
        {
            idle.CancelAfter(TimeSpan.FromSeconds(20));
            int length = await input.ReadAsync(buffer.AsMemory(), idle.Token).ConfigureAwait(false);
            if (length == 0)
                break;
            received += length;
            if (expected is long maximum && received > maximum)
                throw new InvalidDataException("Too many bytes in the response.");
            if (job.CommonsSha1 is not null && output.Length + length > ResourceStore.MaxPresentationImageBytes)
                throw new InvalidDataException("Commons artwork exceeds the supported size.");
            await output.WriteAsync(buffer.AsMemory(0, length), cancellation).ConfigureAwait(false);
        }
        if (expected is long exact && received != exact)
            throw new IOException("Incomplete resource response.");
        if (output.Length == 0)
            throw new InvalidDataException("Empty remote resource.");
        await output.FlushAsync(cancellation).ConfigureAwait(false);
        output.Flush(flushToDisk: true);
        if (size is long whole && output.Length < whole)
        {
            Retry(job, clock);
            return false;
        }
        return true;
    }

    private bool Finish(Job job, string part)
    {
        using (var connection = _database.Open())
        using (var transaction = connection.BeginTransaction(deferred: false))
        {
            LauncherProfile? active = ProfileStore.GetActiveProfile(connection, transaction);
            if (active is null || active.Id != job.Profile || !Allows(active, job.Kind))
                return false;

            using var remove = new SqliteCommand("""
                DELETE FROM resource_downloads WHERE id=$id AND (ready=1 OR $prefetch=1) AND failed=0;
                """, connection, transaction);
            remove.Parameters.AddWithValue("$id", job.Id);
            remove.Parameters.AddWithValue("$prefetch", active.Settings.Resources.Mode == ResourceDownloadMode.Prefetch);
            if (remove.ExecuteNonQuery() != 1)
                return false;
            // A locked game keeps its images (R7): the finished download is dropped.
            if (ResourceStore.IsLocked(connection, transaction, job.Game))
            {
                transaction.Commit();
                return true;
            }

            using var input = File.OpenRead(part);
            if (job.CommonsSha1 is { } expected
                && !Convert.ToHexString(SHA1.HashData(input)).Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The Commons image changed since selection.");
            input.Position = 0;
            _database.Resources.LinkFile(connection, transaction, job.Game, job.Kind, job.Name, input, replaceOccupied: false, commonsPage: job.CommonsPage);
            transaction.Commit();
        }
        _database.Resources.PruneAfterWrite();
        return true;
    }

    private List<Job> Read(long profile)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT r.id, r.game_id, r.kind, r.url, r.name, r.etag, r.attempts, r.retry_at, r.ready,
                r.failed, r.total_bytes, g.title, r.commons_page, r.commons_sha1 FROM resource_downloads r
            JOIN games g ON g.id=r.game_id WHERE r.profile_id=$profile ORDER BY r.rowid;
            """, connection);
        command.Parameters.AddWithValue("$profile", profile);
        using var reader = command.ExecuteReader();
        var jobs = new List<Job>();
        while (reader.Read())
            jobs.Add(new Job(reader.GetString(0), profile, reader.GetInt64(1), (ResourceKind)reader.GetInt32(2), reader.GetString(3),
                reader.GetString(4), reader.IsDBNull(5) ? null : reader.GetString(5), reader.GetInt32(6), reader.GetInt64(7),
                reader.GetBoolean(8), reader.GetBoolean(9), reader.IsDBNull(10) ? null : reader.GetInt64(10), reader.GetString(11),
                reader.IsDBNull(12) ? null : reader.GetString(12), reader.IsDBNull(13) ? null : reader.GetString(13)));
        return jobs;
    }

    private static bool Allows(LauncherProfile profile, ResourceKind kind) =>
        profile.Settings.Resources.Allows(profile.Settings.Interfaces, kind);

    private void SetTransfer(string id, string? etag, long? total)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("UPDATE resource_downloads SET etag=$etag, total_bytes=$total WHERE id=$id;", connection);
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$etag", (object?)etag ?? DBNull.Value);
        command.Parameters.AddWithValue("$total", (object?)total ?? DBNull.Value);
        command.ExecuteNonQuery();
    }

    private void Retry(Job job, TimeProvider clock, RetryConditionHeaderValue? after = null)
    {
        var now = clock.GetUtcNow();
        long until = (now + TimeSpan.FromSeconds(Math.Min(60, 5 * (1 << Math.Min(job.Attempts, 4))))).ToUnixTimeSeconds();
        long? requested = (after?.Date ?? (after?.Delta is { } wait ? now + wait : null))?.ToUnixTimeSeconds();
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            UPDATE resource_downloads SET attempts=min(attempts+1, 30), retry_at=$until WHERE id=$id;
            """, connection);
        command.Parameters.AddWithValue("$id", job.Id);
        command.Parameters.AddWithValue("$until", Math.Max(until, requested ?? 0));
        command.ExecuteNonQuery();
    }

    private void Fail(Job job) => UpdateByProfile(job.Profile, job.Id,
        "UPDATE resource_downloads SET failed=1 WHERE profile_id=$profile AND id=$id;");

    private void UpdateByProfile(long profile, string id, string sql)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(sql, connection);
        command.Parameters.AddWithValue("$profile", profile);
        command.Parameters.AddWithValue("$id", id);
        command.ExecuteNonQuery();
    }

    private FileStream? TryLock()
    {
        string lockPath = Path.Combine(_partials, "worker.lock");
        VerifyPartial(lockPath);
        try { return File.Open(lockPath, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { return null; }
    }

    private void SweepUnusedPartials()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT id FROM resource_downloads;", connection);
        using var reader = command.ExecuteReader();
        var active = new HashSet<string>(StringComparer.Ordinal);
        while (reader.Read())
            active.Add(reader.GetString(0));
        foreach (var part in new DirectoryInfo(_partials).EnumerateFiles("*.part"))
        {
            string id = Path.GetFileNameWithoutExtension(part.Name);
            if (Guid.TryParseExact(id, "N", out _) && !active.Contains(id) && !part.Attributes.HasFlag(FileAttributes.ReparsePoint))
                part.Delete();
        }
    }

    private string PartialPath(string id) => Path.Combine(_partials, Guid.ParseExact(id, "N").ToString("N") + ".part");

    private long PartialLength(string id)
    {
        var path = new FileInfo(PartialPath(id));
        return path.Exists && !path.Attributes.HasFlag(FileAttributes.ReparsePoint) ? path.Length : 0;
    }

    private static void VerifyPartial(string path)
    {
        if (File.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Unexpected link in download cache.");
    }

    private static void VerifyDirectory(string path)
    {
        if (Directory.Exists(path) && File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("Unexpected link in download cache.");
    }

    private void EnsureFreeSpace(long bytes)
    {
        string root = Path.GetPathRoot(_partials)!;
        if (!root.StartsWith(@"\\", StringComparison.Ordinal) && new DriveInfo(root).AvailableFreeSpace < bytes)
            throw new IOException("Insufficient free space.");
    }
}
