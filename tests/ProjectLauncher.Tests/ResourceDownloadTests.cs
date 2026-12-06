using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ResourceDownloadTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-download-test-");
    private string DatabasePath => Path.Combine(_temp.FullName, "data.sqlite");
    private static readonly ProfileSettings Default = new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
    private static readonly byte[] Bytes = [10, 20, 30, 40, 50, 60, 70];

    [Fact]
    public async Task OnDemandAndResourceSelectionPersistAndControlBackgroundProcessing()
    {
        var (database, profile, game) = Setup();
        Assert.True(database.Downloads.Enqueue(profile, game, ResourceKind.Icon, "https://example.test/art", "art.png", false));
        Assert.False(database.Downloads.Enqueue(profile, game, ResourceKind.Icon, "https://example.test/art#duplicate", "art.png", true));
        using var handler = new Handler((_, _) => Task.FromResult(Reply(Bytes)));
        using var client = new HttpClient(handler);

        var reopened = new LauncherDatabase(DatabasePath);
        Assert.Equal(ResourceDownloadMode.OnDemand, reopened.Profiles.GetActiveProfile()!.Settings.Resources.Mode);
        await reopened.Downloads.RunBatchAsync(client);
        Assert.Equal(0, handler.Requests);
        reopened.Profiles.UpdateSettings(profile, Default with { Resources = new ResourcePreferences(0, ResourceDownloadMode.Prefetch) });
        Assert.False(Assert.Single(reopened.Downloads.List(reopened.Profiles.GetActiveProfile()!)).Allowed);
        await reopened.Downloads.RunBatchAsync(client);
        Assert.Equal(0, handler.Requests);

        reopened.Profiles.UpdateSettings(profile, Default with { Resources = new ResourcePreferences(Mode: ResourceDownloadMode.Prefetch) });
        long second = reopened.Profiles.CreateAndActivate("Second", Default);
        await reopened.Downloads.RunBatchAsync(client);
        Assert.Equal(0, handler.Requests);
        reopened.Profiles.Activate(profile);
        await reopened.Downloads.RunBatchAsync(client);
        Assert.Equal(1, handler.Requests);
        Assert.Equal(Bytes.Length, Assert.Single(reopened.Resources.List(game)).Bytes);
        Assert.Empty(reopened.Downloads.List(reopened.Profiles.GetActiveProfile()!));
        reopened.Profiles.Activate(second);
        Assert.Equal(ResourceDownloadMode.OnDemand, reopened.Profiles.GetActiveProfile()!.Settings.Resources.Mode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ResumesAfterAnInterruptedConnectionOrRestartsWhenServerReturnsTheWholeFile(bool partialReply)
    {
        var (database, profile, game) = Setup();
        database.Downloads.Enqueue(profile, game, ResourceKind.Logo, "https://example.test/art", "art.png", true);
        var clock = new TestClock();
        const int offset = 3;
        using var interrupted = new Handler((_, _) =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BrokenStream(Bytes, offset)) };
            response.Content.Headers.ContentLength = Bytes.Length;
            response.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
            return Task.FromResult(response);
        });
        using var offline = new HttpClient(interrupted);
        await database.Downloads.RunBatchAsync(offline, clock);
        var waiting = Assert.Single(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        Assert.Equal(offset, waiting.ReceivedBytes);
        Assert.Equal(1, waiting.Attempts);
        Assert.Empty(database.Resources.List(game));

        var reopened = new LauncherDatabase(DatabasePath);
        using var reconnected = new Handler((request, _) =>
        {
            Assert.Equal($"bytes={offset}-", request.Headers.Range?.ToString());
            Assert.Equal("\"v1\"", request.Headers.IfRange?.EntityTag?.ToString());
            var response = Reply(partialReply ? Bytes[offset..] : Bytes);
            if (partialReply)
            {
                response.StatusCode = HttpStatusCode.PartialContent;
                response.Content.Headers.ContentRange = new ContentRangeHeaderValue(offset, Bytes.Length - 1, Bytes.Length);
            }
            return Task.FromResult(response);
        });
        using var online = new HttpClient(reconnected);
        await reopened.Downloads.RunBatchAsync(online, clock);
        Assert.Equal(0, reconnected.Requests);
        clock.Utc += TimeSpan.FromSeconds(6);
        await reopened.Downloads.RunBatchAsync(online, clock);
        Assert.Equal(1, reconnected.Requests);
        Assert.Empty(reopened.Downloads.List(reopened.Profiles.GetActiveProfile()!));
        Assert.Equal(Bytes.Length, Assert.Single(reopened.Resources.List(game)).Bytes);
        Assert.Equal(Bytes, File.ReadAllBytes(Assert.Single(Directory.EnumerateFiles(Path.Combine(_temp.FullName, "media", "objects")))));
    }

    [Fact]
    public async Task DownloadedResourcesUseTheSameLosslessStorageAsLocalFiles()
    {
        const string name = "manual.pdf";
        byte[] contents = Enumerable.Repeat((byte)0x42, 128 * 1024).ToArray();
        var (database, profile, game) = Setup();
        Assert.True(database.Downloads.Enqueue(profile, game, ResourceKind.Manual, "https://example.test/manual", name, true));
        using var handler = new Handler((_, _) => Task.FromResult(Reply(contents)));
        using var client = new HttpClient(handler);
        await database.Downloads.RunBatchAsync(client);

        string objectDirectory = Path.Combine(_temp.FullName, "media", "objects");
        string stored = Assert.Single(Directory.EnumerateFiles(objectDirectory));
        Assert.Equal(Convert.ToHexString(SHA256.HashData(contents)), Path.GetFileName(stored));
        Assert.Equal(contents, File.ReadAllBytes(stored));
        string local = Path.Combine(_temp.FullName, name);
        File.WriteAllBytes(local, contents);
        database.Resources.Import(game, ResourceKind.Manual, local);
        Assert.Equal(stored, Assert.Single(Directory.EnumerateFiles(objectDirectory)));
        Assert.Empty(database.Downloads.List(database.Profiles.GetActiveProfile()!));
    }

    [Fact]
    public async Task DownloadsThreeConcurrentlyAndStoresOneObjectForIdenticalContent()
    {
        var (database, profile, game) = Setup();
        foreach (string suffix in new[] { "1", "2", "3" })
            database.Downloads.Enqueue(profile, game, ResourceKind.Screenshot, "https://example.test/" + suffix, suffix + ".png", true);
        int starts = 0;
        var allStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler(async (_, token) =>
        {
            if (Interlocked.Increment(ref starts) == 3)
                allStarted.SetResult();
            await allStarted.Task.WaitAsync(TimeSpan.FromSeconds(8), token);
            return Reply(Bytes);
        });
        using var client = new HttpClient(handler);
        await database.Downloads.RunBatchAsync(client);
        Assert.Equal(3, handler.Requests);
        Assert.Single(database.Resources.List(game));
        Assert.Equal(new ResourceUsage(Bytes.Length, 1, 0), database.Resources.Usage());
    }

    [Fact]
    public async Task RemovingAnInFlightJobPreventsItFromAttachingAndDiscardsPartialData()
    {
        var (database, profile, game) = Setup();
        database.Downloads.Enqueue(profile, game, ResourceKind.Icon, "https://example.test/art", "art.png", true);
        string id = Assert.Single(database.Downloads.List(database.Profiles.GetActiveProfile()!)).Id;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var handler = new Handler(async (_, token) =>
        {
            entered.SetResult();
            await release.Task.WaitAsync(TimeSpan.FromSeconds(8), token);
            return Reply(Bytes);
        });
        using var client = new HttpClient(handler);
        Task run = database.Downloads.RunBatchAsync(client);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(8));
        database.Downloads.Remove(profile, id);
        release.SetResult();
        await run;
        await database.Downloads.RunBatchAsync(client);
        Assert.Empty(database.Resources.List(game));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(_temp.FullName, "cache", "downloads"), "*.part"));
    }

    [Fact]
    public async Task RetriesTemporaryServerErrorsButRejectsAnHtmlResponseAndExcludesLinksFromBackups()
    {
        var (database, profile, game) = Setup();
        const string marker = "synthetic-link-secret";
        Assert.Throws<ArgumentException>(() => database.Downloads.Enqueue(profile, game, ResourceKind.Icon, "http://example.test/art", "art.png", true));
        Assert.Throws<ArgumentException>(() => database.Downloads.Enqueue(profile, game, ResourceKind.Icon, "https://example.test/art", "wrong.exe", true));
        database.Downloads.Enqueue(profile, game, ResourceKind.Icon, $"https://example.test/art?token={marker}", "art.png", true);
        var clock = new TestClock();
        int requests = 0;
        using var handler = new Handler((_, _) =>
        {
            if (++requests == 1)
            {
                var busy = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
                busy.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(45));
                return Task.FromResult(busy);
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html>Sign in</html>", System.Text.Encoding.UTF8, "text/html")
            });
        });
        using var client = new HttpClient(handler);
        await database.Downloads.RunBatchAsync(client, clock);
        clock.Utc += TimeSpan.FromSeconds(35);
        await database.Downloads.RunBatchAsync(client, clock);
        Assert.Equal(1, requests);
        clock.Utc += TimeSpan.FromSeconds(11);
        await database.Downloads.RunBatchAsync(client, clock);
        Assert.True(Assert.Single(database.Downloads.List(database.Profiles.GetActiveProfile()!)).Failed);

        string backup = Path.Combine(_temp.FullName, "private.plbackup");
        database.Backups.Export(backup);
        Assert.DoesNotContain(marker, System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(backup)));
        database.Backups.Restore(backup);
        Assert.Empty(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        Assert.Empty(database.Resources.List(game));
    }

    [Fact]
    public async Task AQueuedAlternativeDoesNotReplaceAnExistingManualResource()
    {
        var (database, profile, game) = Setup();
        string path = Path.Combine(_temp.FullName, "manual.png");
        byte[] original = [99, 98, 97];
        File.WriteAllBytes(path, original);
        database.Resources.Import(game, ResourceKind.Logo, path);
        database.Downloads.Enqueue(profile, game, ResourceKind.Logo, "https://example.test/art", "alternative.png", true);
        using var handler = new Handler((_, _) => Task.FromResult(Reply(Bytes)));
        using var client = new HttpClient(handler);
        await database.Downloads.RunBatchAsync(client);
        Assert.Equal("manual.png", Assert.Single(database.Resources.List(game)).Name);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(original)),
            Path.GetFileName(Assert.Single(Directory.EnumerateFiles(Path.Combine(_temp.FullName, "media", "objects")))));
    }

    private (LauncherDatabase Database, long Profile, long Game) Setup()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Profile", Default);
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/game", "Windows"));
        return (database, profile, Assert.Single(database.Library.ListPage().Entries).Id);
    }

    private static HttpResponseMessage Reply(byte[] bytes)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
        response.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
        return response;
    }

    private sealed class Handler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> reply) : HttpMessageHandler
    {
        private int _requests;
        public int Requests => _requests;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _requests);
            return reply(request, cancellationToken);
        }
    }

    private sealed class BrokenStream(byte[] data, int end) : MemoryStream(data)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position >= end)
                throw new IOException("Synthetic disconnection.");
            return base.ReadAsync(buffer[..Math.Min(buffer.Length, end - (int)Position)], cancellationToken);
        }
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Utc { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Utc;
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
