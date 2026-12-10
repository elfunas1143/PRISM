using System.Net;
using System.Net.Http.Headers;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

/// <summary>R14: speed and time left of downloads, the storage breakdown and the monthly play statistics.</summary>
public sealed class DownloadsStorageStatisticsTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-r14-test-");
    private static readonly ProfileSettings Default = new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
    private static readonly DateTimeOffset Start = new(2026, 3, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheMeterMeasuresSpeedAndTimeLeftOnlyFromWhatItSaw()
    {
        var meter = new TransferMeter(TimeSpan.FromSeconds(4));
        Assert.Null(meter.PerSecond);
        meter.Add(Start, 0);
        Assert.Null(meter.PerSecond);
        meter.Add(Start.AddSeconds(0.2), 100);
        Assert.Null(meter.PerSecond);
        Assert.Null(meter.Remaining(1000));
        meter.Add(Start.AddSeconds(2), 1000);
        Assert.Equal(500, meter.PerSecond);
        Assert.Equal(TimeSpan.FromSeconds(6), meter.Remaining(4000));
        Assert.Equal(TimeSpan.Zero, meter.Remaining(1000));
        Assert.Null(meter.Remaining(0));

        // Older samples leave the window: the speed follows the recent transfer.
        meter.Add(Start.AddSeconds(6), 1200);
        meter.Add(Start.AddSeconds(8), 1400);
        Assert.Equal(100, meter.PerSecond!.Value, 3);

        // A stalled transfer has no time left; a restart measures afresh.
        var stalled = new TransferMeter();
        stalled.Add(Start, 50);
        stalled.Add(Start.AddSeconds(3), 50);
        Assert.Equal(0, stalled.PerSecond);
        Assert.Null(stalled.Remaining(100));
        stalled.Add(Start.AddSeconds(4), 10);
        Assert.Null(stalled.PerSecond);
        Assert.Equal(10, stalled.Latest);
    }

    [Fact]
    public void ActivityListsYouTubeDownloadsByStateAndCancelsThem()
    {
        var clock = new TestClock { Utc = Start };
        var activity = new DownloadActivity(clock);
        using var cancel = new CancellationTokenSource();
        var song = activity.Start("track", "Song", "Album", cancel);
        song.Report(0.25);
        clock.Utc = Start.AddSeconds(2);
        song.Report(0.5, "Album · 1/2");
        var listed = Assert.Single(activity.List());
        Assert.Equal(DownloadState.Active, listed.State);
        Assert.Equal(0.5, listed.Fraction);
        Assert.Equal("Album · 1/2", listed.Detail);
        Assert.Equal(TimeSpan.FromSeconds(4), listed.Remaining);
        Assert.True(listed.CanCancel);

        var video = activity.Start("video", "Trailer");
        Assert.False(activity.List().Single(item => item.Id == video.Id).CanCancel);
        Assert.False(activity.Cancel(video.Id));
        video.Fail("network");
        var failed = activity.List().Single(item => item.Id == video.Id);
        Assert.Equal(DownloadState.Failed, failed.State);
        Assert.Equal("network", failed.Error);
        song.Report(0.9);
        Assert.True(activity.Cancel(song.Id));
        Assert.True(cancel.IsCancellationRequested);
        Assert.DoesNotContain(activity.List(), item => item.Id == song.Id);

        for (int index = 0; index < DownloadActivity.FinishedLimit + 5; index++)
            activity.Start("track", $"Done {index}").Complete();
        Assert.Equal(DownloadActivity.FinishedLimit, activity.List().Count);
        Assert.All(activity.List(), item => Assert.Equal(DownloadState.Completed, item.State));
        Assert.Contains(activity.List(), item => item.Title == $"Done {DownloadActivity.FinishedLimit + 4}");
    }

    [Fact]
    public async Task TheQueueReportsSpeedAndTimeLeftWhileTransferringAndListsWhatFinished()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "data.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Profile", Default);
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/game", "Windows", Title: "Game"));
        long game = Assert.Single(database.Library.ListPage().Entries).Id;
        Assert.True(database.Downloads.Enqueue(profile, game, ResourceKind.Icon, "https://example.test/icon", "icon.png", true));
        var clock = new TestClock { Utc = Start };
        var stream = new SteppedStream([1, 2, 3, 4, 5, 6, 7, 8], clock);
        using var handler = new Handler(() =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(stream) };
            response.Content.Headers.ContentLength = 8;
            response.Headers.ETag = new EntityTagHeaderValue("\"v1\"");
            return response;
        });
        using var client = new HttpClient(handler);
        Task run = database.Downloads.RunBatchAsync(client, clock);
        await stream.Midway.Task.WaitAsync(TimeSpan.FromSeconds(8));

        var item = Assert.Single(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        Assert.True(item.Active);
        Assert.Equal(game, item.GameId);
        Assert.Equal(4, item.ReceivedBytes);
        Assert.Equal(4, item.BytesPerSecond);
        Assert.Equal(TimeSpan.FromSeconds(1), item.Remaining);
        Assert.Empty(database.Downloads.Completed(profile));

        stream.Release.SetResult();
        await run;
        Assert.Empty(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        var done = Assert.Single(database.Downloads.Completed(profile));
        Assert.Equal(("Game", ResourceKind.Icon, 8L), (done.Game, done.Kind, done.Bytes));
        Assert.Empty(database.Downloads.Completed(profile + 1));
        database.Downloads.ClearCompleted(profile);
        Assert.Empty(database.Downloads.Completed(profile));
        Assert.Single(database.Resources.List(game));
    }

    [Fact]
    public void StorageSplitsByTypeOnceAndListsTheLargestFiles()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "data.sqlite"));
        database.Profiles.CreateAndActivate("Profile", Default);
        foreach (string title in new[] { "Alpha", "Beta" })
            database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/" + title, "Windows", Title: title));
        var games = database.Library.ListPage().Entries.ToDictionary(entry => entry.Title, entry => entry.Id);
        string File(string name, int size)
        {
            string path = Path.Combine(_temp.FullName, name);
            System.IO.File.WriteAllBytes(path, Enumerable.Range(0, size).Select(value => (byte)(value * 7 + name.Length)).ToArray());
            return path;
        }
        string shared = File("shared.png", 300);
        database.Resources.Import(games["Alpha"], ResourceKind.FrontCover, File("big.png", 900));
        database.Resources.Import(games["Alpha"], ResourceKind.Icon, shared);
        database.Resources.Import(games["Beta"], ResourceKind.Screenshot, shared);
        database.Resources.Import(games["Beta"], ResourceKind.Screenshot, File("shot.png", 500));

        var kinds = database.Resources.UsageByKind();
        Assert.Equal(database.Resources.Usage().Bytes, kinds.Sum(kind => kind.Bytes));
        Assert.Equal([ResourceKind.FrontCover, ResourceKind.Screenshot, ResourceKind.Icon], kinds.Select(kind => kind.Kind));
        Assert.Equal(new ResourceKindUsage(ResourceKind.Icon, 300, 1), kinds[2]);

        var largest = database.Resources.Largest(2);
        Assert.Equal([900L, 500L], largest.Select(item => item.Bytes));
        Assert.Equal(("Alpha", ResourceKind.FrontCover), (largest[0].Game, largest[0].Kind));
        Assert.Equal(2, database.Resources.Largest().Single(item => item.Bytes == 300).Games);
    }

    [Fact]
    public void PlayTimePerMonthCountsOnlyRecordedSessions()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "data.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Profile", Default);
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/game", "Windows", Title: "Game"));
        long game = Assert.Single(database.Library.ListPage().Entries).Id;
        void Play(DateTimeOffset at, TimeSpan? length)
        {
            long session = database.Sessions.Begin(profile, game, at);
            if (length is { } duration)
                database.Sessions.Observe(session, new SessionObservation(at, at + duration));
            database.Sessions.Close(session);
        }
        Play(new DateTimeOffset(2026, 3, 2, 10, 0, 0, TimeSpan.Zero), TimeSpan.FromHours(2));
        Play(new DateTimeOffset(2026, 3, 20, 10, 0, 0, TimeSpan.Zero), null);
        Play(new DateTimeOffset(2026, 1, 15, 10, 0, 0, TimeSpan.Zero), TimeSpan.FromMinutes(30));
        Play(new DateTimeOffset(2025, 1, 15, 10, 0, 0, TimeSpan.Zero), TimeSpan.FromHours(9));
        // 23:30 UTC on 31 January is already February in UTC+2.
        Play(new DateTimeOffset(2026, 1, 31, 23, 30, 0, TimeSpan.Zero), TimeSpan.FromMinutes(10));

        var zone = TimeZoneInfo.CreateCustomTimeZone("UTC+2", TimeSpan.FromHours(2), "UTC+2", "UTC+2");
        var months = database.Sessions.ByMonth(profile, zone, Start, 3);
        Assert.Equal([(2026, 1), (2026, 2), (2026, 3)], months.Select(month => (month.Year, month.Month)));
        Assert.Equal(new MonthlyPlay(2026, 1, TimeSpan.FromMinutes(30), 1, 0), months[0]);
        Assert.Equal(new MonthlyPlay(2026, 2, TimeSpan.FromMinutes(10), 1, 0), months[1]);
        Assert.Equal(new MonthlyPlay(2026, 3, TimeSpan.FromHours(2), 2, 1), months[2]);
        Assert.Equal(12, database.Sessions.ByMonth(profile, TimeZoneInfo.Utc, Start).Count);
        Assert.All(database.Sessions.ByMonth(profile + 1, TimeZoneInfo.Utc, Start), month => Assert.Equal((TimeSpan.Zero, 0), (month.Observed, month.Launches)));
    }

    /// <summary>Gives four bytes a second later, then waits for the test before giving the rest.</summary>
    private sealed class SteppedStream(byte[] data, TestClock clock) : MemoryStream(data)
    {
        public readonly TaskCompletionSource Midway = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position == 0)
            {
                clock.Utc = clock.Utc.AddSeconds(1);
                return await base.ReadAsync(buffer[..4], cancellationToken);
            }
            if (Position == 4)
            {
                Midway.TrySetResult();
                await Release.Task.WaitAsync(TimeSpan.FromSeconds(8), cancellationToken);
            }
            return await base.ReadAsync(buffer, cancellationToken);
        }
    }

    private sealed class Handler(Func<HttpResponseMessage> reply) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(reply());
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Utc { get; set; }
        public override DateTimeOffset GetUtcNow() => Utc;
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _temp.Delete(recursive: true);
    }
}

/// <summary>
/// R14-04: a real small download through the resource queue, cancelled in the middle and then retried until it is
/// stored. Category Live: run with scripts/ProvidersLive.ps1 -Filter ResourceQueueLiveTests (needs a connection).
/// </summary>
[Trait("Category", "Live")]
public sealed class ResourceQueueLiveTests : IDisposable
{
    private const string File = "https://upload.wikimedia.org/wikipedia/commons/4/47/PNG_transparency_demonstration_1.png";
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-r14-live-");

    [Fact]
    public async Task ARealSmallDownloadIsCancelledMidwayAndThenRetriedToTheEnd()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "data.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Profile", new ProfileSettings(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/game", "Windows", Title: "Live"));
        long game = Assert.Single(database.Library.ListPage().Entries).Id;
        Assert.True(database.Downloads.Enqueue(profile, game, ResourceKind.Screenshot, File, "live.png", true));

        using var cancellation = new CancellationTokenSource();
        var cutting = new CuttingHandler(cancellation) { InnerHandler = new HttpClientHandler() };
        using (var client = new HttpClient(cutting))
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ProjectLauncher/0.1 (personal desktop artwork)");
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => database.Downloads.RunBatchAsync(client, cancellation: cancellation.Token));
        }
        var waiting = Assert.Single(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        Assert.False(waiting.Failed);
        Assert.Empty(database.Resources.List(game));

        database.Downloads.RequestNow(profile, waiting.Id);
        using (var client = new HttpClient())
        {
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ProjectLauncher/0.1 (personal desktop artwork)");
            client.Timeout = TimeSpan.FromSeconds(60);
            await database.Downloads.RunBatchAsync(client);
        }
        Assert.Empty(database.Downloads.List(database.Profiles.GetActiveProfile()!));
        var done = Assert.Single(database.Downloads.Completed(profile));
        Assert.True(done.Bytes > 50_000);
        Assert.Equal(done.Bytes, Assert.Single(database.Resources.List(game)).Bytes);
    }

    /// <summary>Cancels the transfer once the first bytes of the real response have been read.</summary>
    private sealed class CuttingHandler(CancellationTokenSource cancellation) : DelegatingHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var response = await base.SendAsync(request, token);
            var inner = await response.Content.ReadAsStreamAsync(token);
            var content = new StreamContent(new CuttingStream(inner, cancellation));
            foreach (var header in response.Content.Headers)
                content.Headers.TryAddWithoutValidation(header.Key, header.Value);
            response.Content = content;
            return response;
        }
    }

    private sealed class CuttingStream(Stream inner, CancellationTokenSource cancellation) : Stream
    {
        private long _read;
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        {
            if (_read > 0)
                cancellation.Cancel();
            int length = await inner.ReadAsync(buffer[..Math.Min(buffer.Length, 4096)], token);
            _read += length;
            return length;
        }
        public override int Read(byte[] buffer, int offset, int count) => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();
            base.Dispose(disposing);
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
    }
}
