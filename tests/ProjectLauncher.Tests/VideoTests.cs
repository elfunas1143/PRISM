using System.Net;
using System.Net.Http.Headers;
using ProjectLauncher.Core;
using ProjectLauncher.Vlc;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class VideoTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-video-test-");

    [Theory]
    [InlineData("Chrono Trigger - Official Launch Trailer", VideoKind.Trailer)]
    [InlineData("Halo 3 tráiler oficial español", VideoKind.Trailer)]
    [InlineData("Super Mario 64 Japanese TV Commercial", VideoKind.Advertisement)]
    [InlineData("Anuncio de televisión de Pokémon Rojo", VideoKind.Advertisement)]
    [InlineData("Hideo Kojima interview about Metal Gear Solid", VideoKind.Interview)]
    [InlineData("The Story of Final Fantasy - Documentary", VideoKind.Documentary)]
    [InlineData("Halo Reach Developer Diary #2", VideoKind.DevDiary)]
    [InlineData("Diario de desarrollo de Zelda", VideoKind.DevDiary)]
    [InlineData("Some video", VideoKind.Other)]
    public void TitlesAreSortedIntoKinds(string title, VideoKind kind) => Assert.Equal(kind, VideoClassifier.Kind(title));

    [Theory]
    [InlineData("Chrono Trigger Gameplay Walkthrough Part 1", 1_800_000L, true)]
    [InlineData("Let's Play Chrono Trigger #12", 1_200_000L, true)]
    [InlineData("Chrono Trigger Longplay", 0L, true)]
    [InlineData("Chrono Trigger [No Commentary]", 600_000L, true)]
    [InlineData("Chrono Trigger speedrun any%", 0L, true)]
    [InlineData("Chrono Trigger guía completa", 0L, true)]
    [InlineData("Chrono Trigger - full movie 4 hours", 14_400_000L, true)]
    [InlineData("Chrono Trigger Gameplay Trailer", 120_000L, false)]
    [InlineData("Chrono Trigger - Official Launch Trailer", 95_000L, false)]
    [InlineData("The Story of Chrono Trigger - Documentary", 5_400_000L, false)]
    [InlineData("Chrono Trigger developer interview", 900_000L, false)]
    public void GameplayIsRecognisedAndTrailersAreNot(string title, long durationMs, bool gameplay) =>
        Assert.Equal(gameplay, VideoClassifier.IsGameplay(title, durationMs));

    [Fact]
    public void QueriesUseTheProgramsLanguageFirstAndNeverAskForGameplay()
    {
        var game = Game("Chrono Trigger (DS Edition)");
        var details = new GameDetails(OriginalTitle: "クロノ・トリガー");
        var spanish = VideoQueries.For(game, details, LauncherLanguage.Spanish);
        Assert.StartsWith("Chrono Trigger (DS Edition) tráiler", spanish[0]);
        Assert.Contains(spanish, query => query == "Chrono Trigger trailer");
        Assert.Contains(spanish, query => query == "クロノ・トリガー PV");
        Assert.Contains(spanish, query => query.Contains("entrevista", StringComparison.Ordinal));
        Assert.DoesNotContain(spanish, query => query.Contains("gameplay", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(spanish.Count, spanish.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var english = VideoQueries.For(game, details, LauncherLanguage.English);
        Assert.Equal("Chrono Trigger (DS Edition) official trailer", english[0]);
        Assert.DoesNotContain(english, query => query.Contains("tráiler", StringComparison.Ordinal));
    }

    private const string SearchJson = """
        {"_type": "playlist", "entries": [
          {"id": "AAAAAAAAAAA", "title": "Chrono Trigger - Official Trailer", "duration": 95, "channel": "Square Enix"},
          {"id": "BBBBBBBBBBB", "title": "Chrono Trigger Gameplay Walkthrough Part 1", "duration": 1800, "channel": "Player"},
          {"id": "CCCCCCCCCCC", "title": "Chrono Trigger tráiler oficial español", "duration": 90, "channel": "Square Enix ES"},
          {"id": "DDDDDDDDDDD", "title": "Live!", "live_status": "is_live"},
          {"id": "short", "title": "Broken id"},
          {"id": "EEEEEEEEEEE", "title": "Chrono Trigger short", "url": "https://www.youtube.com/shorts/EEEEEEEEEEE"},
          {"id": "FFFFFFFFFFF", "title": "Chrono Trigger developer interview", "channel": "Square Enix"}
        ]}
        """;

    [Fact]
    public void SearchResultsLeaveGameplayOutAndPutTheProgramsLanguageFirst()
    {
        var spanish = VideoSearch.Parse(SearchJson, "Chrono Trigger tráiler", LauncherLanguage.Spanish);
        Assert.Equal(1, spanish.ExcludedGameplay);
        Assert.Equal(["CCCCCCCCCCC", "AAAAAAAAAAA", "FFFFFFFFFFF"], spanish.Candidates.Select(candidate => candidate.Id).ToArray());
        Assert.Equal(VideoKind.Interview, spanish.Candidates[2].Kind);
        Assert.Equal(95_000, spanish.Candidates[1].DurationMs);
        Assert.Null(spanish.Candidates[2].DurationMs);
        Assert.Equal("youtube:AAAAAAAAAAA", spanish.Candidates[1].Source);
        Assert.Equal("https://i.ytimg.com/vi/AAAAAAAAAAA/hqdefault.jpg", spanish.Candidates[1].Thumbnail);
        var english = VideoSearch.Parse(SearchJson, "Chrono Trigger trailer", LauncherLanguage.English);
        Assert.Equal("AAAAAAAAAAA", english.Candidates[0].Id);

        var merged = VideoSearch.Merge([spanish, english]);
        Assert.Equal(3, merged.Candidates.Count);
        Assert.Equal(2, merged.ExcludedGameplay);
        Assert.Empty(VideoSearch.Parse("""{"_type": "playlist", "entries": []}""", "x", LauncherLanguage.Spanish).Candidates);
        Assert.Equal("ytsearch20:Chrono Trigger", VideoSearch.SearchUrl("Chrono Trigger", 20));
    }

    [Fact]
    public async Task SearchingFailsClearlyAndCanBeCancelled()
    {
        var search = new VideoSearch(new Backend { Offline = true });
        await Assert.ThrowsAsync<YouTubeException>(() => search.SearchAsync("Chrono Trigger", LauncherLanguage.Spanish));
        await Assert.ThrowsAsync<ArgumentException>(() => search.SearchAsync(" ", LauncherLanguage.Spanish));
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new VideoSearch(new Backend()).SearchAsync("x", LauncherLanguage.Spanish, cancellation: cancel.Token));
        var found = await new VideoSearch(new Backend()).SearchAsync("Chrono", LauncherLanguage.Spanish);
        Assert.Equal(3, found.Candidates.Count);
    }

    [Theory]
    [InlineData(0, 720)]
    [InlineData(800_000, 360)]
    [InlineData(3_000_000, 480)]
    [InlineData(6_000_000, 720)]
    [InlineData(20_000_000, 1080)]
    public void TheQualityFollowsTheConnection(double bitsPerSecond, int height) => Assert.Equal(height, VideoQuality.ForBandwidth(bitsPerSecond));

    [Fact]
    public void AFixedQualityOverridesTheMeasurement()
    {
        Assert.Equal(480, VideoQuality.Choose(480, 20_000_000));
        Assert.Equal(1080, VideoQuality.Choose(0, 20_000_000));
        Assert.Equal(1080, new VideoPreferences { MeasuredBitsPerSecond = 20_000_000 }.Height);
        Assert.Equal(0, new VideoPreferences { Quality = 999 }.Validated().Quality);
    }

    [Fact]
    public void VideosAreStoredPerGameWithoutDuplicatesAndShareDownloads()
    {
        var (database, profile) = Library();
        database.Library.Import(new GameImport(GameSource.Cloud, "https://play.example.test/chrono", "Cloud", Title: "Chrono Trigger"));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://play.example.test/cross", "Cloud", Title: "Chrono Cross"));
        var games = database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id);
        var videos = database.Videos;

        long trailer = videos.Add(games["Chrono Trigger"], "Chrono Trigger - Official Trailer", VideoKind.Trailer, "youtube:AAAAAAAAAAA", "Square Enix", 95_000);
        Assert.Equal(trailer, videos.Add(games["Chrono Trigger"], "again", VideoKind.Other, "youtube:AAAAAAAAAAA"));
        string local = Path.Combine(_temp.FullName, "Chrono_Trigger_making_of.mp4");
        File.WriteAllText(local, "video");
        long making = videos.AddLocal(games["Chrono Trigger"], local);
        Assert.Throws<ArgumentException>(() => videos.AddLocal(games["Chrono Trigger"], Write("notes.txt")));
        Assert.Throws<FileNotFoundException>(() => videos.AddLocal(games["Chrono Trigger"], Path.Combine(_temp.FullName, "missing.mp4")));

        var list = videos.List(games["Chrono Trigger"]);
        Assert.Equal(2, list.Count);
        Assert.Equal(VideoKind.Trailer, list[0].Kind);
        Assert.Equal(VideoKind.DevDiary, videos.Get(making)!.Kind);
        Assert.Equal("Chrono Trigger making of", videos.Get(making)!.Title);
        Assert.True(videos.Get(making)!.Offline);
        Assert.False(videos.Get(trailer)!.Offline);
        Assert.Equal("AAAAAAAAAAA", videos.Get(trailer)!.YouTubeId);

        videos.SetKind(making, VideoKind.Documentary);
        videos.Rename(making, "  Cómo se hizo  ");
        Assert.Equal(VideoKind.Documentary, videos.Get(making)!.Kind);
        Assert.Equal("Cómo se hizo", videos.Get(making)!.Title);

        // A download serves every game with the same video, and comes along when another game adds it later.
        string picture = Write("a.video.mp4"), sound = Write("a.audio.m4a");
        videos.SetDownload("youtube:AAAAAAAAAAA", picture, sound);
        Assert.True(videos.Get(trailer)!.Downloaded);
        long shared = videos.Add(games["Chrono Cross"], "Trailer", VideoKind.Trailer, "youtube:AAAAAAAAAAA");
        Assert.True(videos.Get(shared)!.Offline);
        Assert.Equal(new Dictionary<long, int> { [games["Chrono Trigger"]] = 2, [games["Chrono Cross"]] = 1 }, videos.Counts());
        // The Shelf television lists every game's videos, the one added last first.
        Assert.Equal([shared, making, trailer], videos.All().Select(video => video.Id));

        // Removing it from one game keeps the files the other still uses; a local file is never handed back.
        Assert.Empty(videos.Remove(trailer));
        Assert.Equal([picture, sound], videos.Remove(shared));
        Assert.Empty(videos.Remove(making));
        Assert.Empty(videos.Remove(making));
        Assert.True(File.Exists(local));

        long again = videos.Add(games["Chrono Cross"], "Trailer", VideoKind.Trailer, "youtube:AAAAAAAAAAA");
        videos.SetDownload("youtube:AAAAAAAAAAA", picture, null);
        Assert.Equal([picture], videos.RemoveDownload("youtube:AAAAAAAAAAA"));
        Assert.Null(videos.Get(again)!.VideoFile);

        // Persisted, and removed with the game.
        var reopened = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        Assert.Single(reopened.Videos.List(games["Chrono Cross"]));
    }

    [Fact]
    public void VideoPreferencesArePerProfileAndValidated()
    {
        var (database, profile) = Library();
        Assert.Equal(VideoPreferences.Default, database.GetVideoPreferences(profile));
        database.SaveVideoPreferences(profile, new VideoPreferences
        {
            Quality = 480, Television = TelevisionStyle.Crt, Scanlines = true, Curvature = true, Volume = 300, Aspect = (TelevisionAspect)9
        });
        var saved = database.GetVideoPreferences(profile);
        Assert.Equal(480, saved.Quality);
        Assert.Equal(TelevisionStyle.Crt, saved.Television);
        Assert.True(saved.Scanlines && saved.Curvature);
        Assert.Equal(100, saved.Volume);
        Assert.Equal(TelevisionAspect.Fit, saved.Aspect);
    }

    [Fact]
    public void TheTelevisionDefaultsToAWidescreenCrtAndItsUnitIsValidated()
    {
        var (database, profile) = Library();
        var defaults = database.GetVideoPreferences(profile);
        // R11: the widescreen CRT on a wooden unit, with its curved glass and darker corners.
        Assert.Equal(TelevisionStyle.CrtWide, defaults.Television);
        Assert.True(defaults.Television.IsTube() && defaults.Curvature && defaults.Vignette);
        Assert.Equal(ShelfMaterial.Wood, defaults.Stand.Material);
        Assert.Equal(TelevisionStyle.CrtWide, TelevisionStyles.Ordered[0]);
        Assert.Equal(Enum.GetValues<TelevisionStyle>().Length, TelevisionStyles.Ordered.Distinct().Count());
        Assert.False(TelevisionStyle.Modern.IsTube() || TelevisionStyle.Lcd.IsTube());
        database.SaveVideoPreferences(profile, defaults with { Television = TelevisionStyle.Modern, Sharpness = true, Stand = new("#8A5A33", ShelfMaterial.Lacquer) });
        var saved = database.GetVideoPreferences(profile);
        Assert.Equal(TelevisionStyle.Modern, saved.Television);
        Assert.True(saved.Sharpness);
        Assert.Equal(new ShelfSurface("8a5a33", ShelfMaterial.Lacquer), saved.Stand);
        database.SaveVideoPreferences(profile, saved with { Television = (TelevisionStyle)42, Stand = new("not a colour", (ShelfMaterial)99) });
        var repaired = database.GetVideoPreferences(profile);
        Assert.Equal(TelevisionStyle.CrtWide, repaired.Television);
        Assert.Equal(VideoPreferences.Default.Stand, repaired.Stand);
    }

    [Fact]
    public async Task DownloadedVideosKeepPictureAndSoundApartWithoutReencoding()
    {
        var backend = new Backend();
        string target = Path.Combine(_temp.FullName, "AAAAAAAAAAA");
        var files = await backend.DownloadVideoAsync("AAAAAAAAAAA", target, 720, null, default);
        Assert.EndsWith(".video.mp4", files.Video);
        Assert.EndsWith(".audio.m4a", files.Audio);
        Assert.Contains("[vcodec^=avc1]", YtDlpBackend.VideoFormat(720));
        Assert.Contains("[height<=720]", YtDlpBackend.VideoFormat(720));
        var resolve = YtDlpBackend.ResolveVideoArguments("AAAAAAAAAAA", 480);
        Assert.Contains("urls", resolve);
        Assert.DoesNotContain("--merge-output-format", resolve);
        Assert.Equal("--", resolve[^2]);
    }

    [Fact]
    public async Task TheLocalProxyServesBoundedRangesAndMeasuresTheConnection()
    {
        var content = new byte[RangedHttpStream.ChunkSize + 5000];
        new Random(11).NextBytes(content);
        using var client = new HttpClient(new RangeServer(content));
        using var proxy = new LocalStreamProxy(client);
        string local = proxy.Register($"https://media.example.test/videoplayback?mime=video%2Fmp4&clen={content.Length}");
        Assert.StartsWith("http://127.0.0.1:", local);
        Assert.Throws<ArgumentException>(() => proxy.Register("http://insecure.example/video"));

        using var plain = new HttpClient();
        var whole = await plain.GetAsync(local);
        Assert.Equal(HttpStatusCode.OK, whole.StatusCode);
        Assert.Equal("video/mp4", whole.Content.Headers.ContentType!.MediaType);
        Assert.Equal(content, await whole.Content.ReadAsByteArrayAsync());
        Assert.True(proxy.BitsPerSecond > 0);

        using var request = new HttpRequestMessage(HttpMethod.Get, local);
        request.Headers.Range = new RangeHeaderValue(100, 199);
        var part = await plain.SendAsync(request);
        Assert.Equal(HttpStatusCode.PartialContent, part.StatusCode);
        Assert.Equal(content.AsSpan(100, 100).ToArray(), await part.Content.ReadAsByteArrayAsync());
        Assert.Equal(content.Length, part.Content.Headers.ContentRange!.Length);

        Assert.Equal(HttpStatusCode.NotFound, (await plain.GetAsync($"http://127.0.0.1:{proxy.Port}/s/unknown")).StatusCode);
        proxy.Clear();
        Assert.Equal(HttpStatusCode.NotFound, (await plain.GetAsync(local)).StatusCode);
        Assert.Equal((5L, (long?)null), LocalStreamProxy.ParseRange("bytes=5-"));
        Assert.Null(LocalStreamProxy.ParseRange("items=1-2"));
    }

    [Fact]
    public async Task LibVlcDecodesPictureAndSoundOfAVideoWithItsSoundApart()
    {
        string video = Path.Combine(_temp.FullName, "clip.avi");
        string sound = Path.Combine(_temp.FullName, "clip.wav");
        SyntheticVideo.WriteAvi(video, width: 64, height: 48, fps: 10, seconds: 2, audio: false);
        SyntheticVideo.WriteWav(sound, seconds: 2);
        using var decoder = new VlcVideoDecoder();
        Assert.True(decoder.Open(video, sound));
        var left = new float[4096];
        var right = new float[4096];
        byte[] frame = [];
        long seen = 0;
        int frames = 0, samples = 0;
        float peak = 0;
        var colours = new HashSet<int>();
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (!decoder.Ended && !decoder.Failed && DateTime.UtcNow < deadline)
        {
            long number = decoder.CopyFrame(ref frame, seen, out int width, out int height);
            if (number != seen)
            {
                seen = number;
                frames++;
                Assert.Equal((64, 48), (width, height));
                Assert.Equal(64 * 48 * 4, frame.Length);
                colours.Add(frame[0] << 16 | frame[1] << 8 | frame[2]);
                Assert.Equal(255, frame[3]);
                // Rows come top down: the synthetic picture is green at the top, so the first row is greener than the last.
                int Green(int row) => Enumerable.Range(0, 64).Sum(x => frame[(row * 64 + x) * 4 + 1]) / 64;
                Assert.True(Green(0) > Green(47) + 100, $"top {Green(0)}, bottom {Green(47)}");
            }
            int read = decoder.ReadAudio(left, right, left.Length);
            for (int index = 0; index < read; index++)
                peak = Math.Max(peak, Math.Abs(right[index]));
            samples += read;
            await Task.Delay(10);
        }
        Assert.False(decoder.Failed);
        Assert.True(decoder.Ended);
        Assert.InRange(frames, 5, 40);
        Assert.InRange(samples, VlcVideoDecoder.SampleRate, VlcVideoDecoder.SampleRate * 3);
        Assert.InRange(peak, 0.2f, 0.5f);
        Assert.InRange(decoder.Length, 1500, 2500);
        Assert.True(colours.Count > 1);
    }

    [Fact]
    public async Task LibVlcPausesResumesAndSeeksAVideo()
    {
        string video = Path.Combine(_temp.FullName, "long.avi");
        SyntheticVideo.WriteAvi(video, width: 32, height: 24, fps: 10, seconds: 6);
        using var decoder = new VlcVideoDecoder();
        Assert.True(decoder.Open(video));
        var left = new float[4096];
        var right = new float[4096];
        async Task Drain(int milliseconds)
        {
            var until = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (DateTime.UtcNow < until)
            {
                decoder.ReadAudio(left, right, left.Length);
                await Task.Delay(10);
            }
        }
        await Drain(800);
        decoder.Pause();
        Assert.False(decoder.Playing);
        await Drain(300);
        long paused = decoder.Time;
        await Drain(500);
        Assert.InRange(decoder.Time, paused - 50, paused + 150);
        decoder.Resume();
        decoder.Seek(4000);
        await Drain(600);
        Assert.InRange(decoder.Time, 3900, 5800);
        decoder.Stop();
        Assert.False(decoder.Loaded);
    }

    private (LauncherDatabase Database, long Profile) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        return (database, database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid)));
    }

    private string Write(string name)
    {
        string path = Path.Combine(_temp.FullName, name);
        File.WriteAllText(path, name);
        return path;
    }

    private static GameEntry Game(string title) => new(1, GameSource.Cloud, "x", title, "", "");

    private sealed class Backend : IYouTubeBackend
    {
        public bool Offline;
        public bool Available => true;
        public Task<string> ReadAsync(string url, CancellationToken cancellation) => Task.FromResult(SearchJson);

        public Task<string> ListAsync(string url, int limit, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            if (Offline)
                throw new YouTubeException("ERROR: Unable to download API page: [Errno 11001] getaddrinfo failed");
            return Task.FromResult(SearchJson);
        }

        public Task<string> ResolveAudioAsync(string videoId, CancellationToken cancellation) => throw new NotSupportedException();
        public Task<string> DownloadAsync(string videoId, string target, IProgress<double>? progress, CancellationToken cancellation) => throw new NotSupportedException();
        public Task<byte[]?> ImageAsync(string url, CancellationToken cancellation) => Task.FromResult<byte[]?>(null);
        public Task<VideoStreams> ResolveVideoAsync(string videoId, int maxHeight, CancellationToken cancellation) =>
            Task.FromResult(new VideoStreams("https://video.example/v", "https://video.example/a", maxHeight));

        public Task<VideoStreams> DownloadVideoAsync(string videoId, string target, int maxHeight, IProgress<double>? progress, CancellationToken cancellation)
        {
            File.WriteAllText(target + ".video.mp4", "v");
            File.WriteAllText(target + ".audio.m4a", "a");
            return Task.FromResult(new VideoStreams(target + ".video.mp4", target + ".audio.m4a", maxHeight));
        }
    }

    private sealed class RangeServer(byte[] content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(Send(request, cancellationToken));

        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var range = request.Headers.Range!.Ranges.Single();
            long from = range.From!.Value, last = Math.Min(range.To!.Value, content.Length - 1);
            Thread.Sleep(2);
            var body = new ByteArrayContent(content, (int)from, (int)(last - from + 1));
            body.Headers.ContentRange = new ContentRangeHeaderValue(from, last, content.Length);
            return new HttpResponseMessage(HttpStatusCode.PartialContent) { Content = body };
        }
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
