using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class YouTubeMusicTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-youtube-test-");

    private const string Playlist = """
        {"_type": "playlist", "id": "OLAK5uy_abcdefghijklmnop", "title": "Album - Chrono Trigger Original Soundtrack",
         "channel": "Yasunori Mitsuda - Topic", "release_year": 1995,
         "thumbnails": [{"url": "https://i.ytimg.com/small.jpg", "width": 120}, {"url": "https://i.ytimg.com/large.jpg", "width": 1200},
                        {"url": "http://insecure.example/huge.jpg", "width": 4000}],
         "entries": [
           {"id": "AAAAAAAAAAA", "title": "Prelude", "duration": 95.5, "channel": "Yasunori Mitsuda - Topic"},
           {"id": "BBBBBBBBBBB", "title": "[Deleted video]", "duration": null},
           {"id": "CCCCCCCCCCC", "title": "Main Theme", "duration": 180, "channel": "Yasunori Mitsuda - Topic"},
           {"id": "AAAAAAAAAAA", "title": "Prelude (again)", "duration": 95},
           {"id": "bad id", "title": "Broken"}
         ]}
        """;

    [Theory]
    [InlineData("https://www.youtube.com/playlist?list=PLabcdefghij123", "https://www.youtube.com/playlist?list=PLabcdefghij123")]
    [InlineData("music.youtube.com/playlist?list=OLAK5uy_abcdefghijklmnop", "https://www.youtube.com/playlist?list=OLAK5uy_abcdefghijklmnop")]
    [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ&list=PLabcdefghij123&index=2", "https://www.youtube.com/playlist?list=PLabcdefghij123")]
    [InlineData("https://youtu.be/dQw4w9WgXcQ?t=10", "https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://m.youtube.com/watch?v=dQw4w9WgXcQ", "https://www.youtube.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("PLabcdefghij123", "https://www.youtube.com/playlist?list=PLabcdefghij123")]
    public void LinksAreNormalized(string text, string expected)
    {
        Assert.True(YouTubeLinks.TryNormalize(text, out string url));
        Assert.Equal(expected, url);
    }

    [Theory]
    [InlineData("")]
    [InlineData("https://example.com/watch?v=dQw4w9WgXcQ")]
    [InlineData("https://www.youtube.com/watch?v=short")]
    [InlineData("file:///C:/music.mp3")]
    [InlineData("--exec calc")]
    public void OtherTextIsRejected(string text) => Assert.False(YouTubeLinks.TryNormalize(text, out _));

    [Fact]
    public void PlaylistsBecomeAlbumProposals()
    {
        var (proposal, thumbnail) = YouTubeMusic.Parse(Playlist, "https://www.youtube.com/playlist?list=OLAK5uy_abcdefghijklmnop");
        Assert.Equal("Chrono Trigger Original Soundtrack", proposal.Title);
        Assert.Equal("Yasunori Mitsuda", proposal.Artist);
        Assert.Equal("1995", proposal.Year);
        Assert.Equal(MusicKind.OtherMedia, proposal.Suggested);
        Assert.Equal(["youtube:AAAAAAAAAAA", "youtube:CCCCCCCCCCC"], proposal.Tracks.Select(track => track.Path).ToArray());
        Assert.Equal(["Prelude", "Main Theme"], proposal.Tracks.Select(track => track.Title).ToArray());
        Assert.Equal([1, 2], proposal.Tracks.Select(track => track.Number).ToArray());
        Assert.Equal([95_500L, 180_000L], proposal.Tracks.Select(track => track.DurationMs).ToArray());
        Assert.Equal("https://i.ytimg.com/large.jpg", thumbnail);
    }

    [Fact]
    public void SingleVideosBecomeOneSongAlbums()
    {
        var (proposal, thumbnail) = YouTubeMusic.Parse("""
            {"_type": "video", "id": "dQw4w9WgXcQ", "title": "Song (Official Audio)", "track": "Song", "artist": "Singer",
             "album": "First Record", "duration": 213, "upload_date": "20091025"}
            """, "https://www.youtube.com/watch?v=dQw4w9WgXcQ");
        Assert.Equal(("First Record", "Singer", "2009"), (proposal.Title, proposal.Artist, proposal.Year));
        Assert.Equal("Song", Assert.Single(proposal.Tracks).Title);
        Assert.Equal(MusicKind.Single, proposal.Suggested);
        Assert.Equal("https://i.ytimg.com/vi/dQw4w9WgXcQ/hqdefault.jpg", thumbnail);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"_type": "playlist", "title": "Empty", "entries": []}""")]
    [InlineData("[1, 2]")]
    public void UnusableAnswersAreRejected(string json) =>
        Assert.Throws<YouTubeException>(() => YouTubeMusic.Parse(json, "https://www.youtube.com/playlist?list=PLabcdefghij123"));

    [Fact]
    public async Task ImportedAlbumsStreamThenPlayFromTheirDownloads()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        var backend = new FakeBackend(Playlist);
        var youtube = new YouTubeMusic(database.Music, backend, Path.Combine(_temp.FullName, "downloads"));

        var proposal = await youtube.ReadAsync("https://music.youtube.com/playlist?list=OLAK5uy_abcdefghijklmnop");
        Assert.Equal(".png", proposal.EmbeddedExtension);
        long album = database.Music.Import(proposal, MusicKind.Game);
        var tracks = database.Music.Tracks(album);
        Assert.All(tracks, track => Assert.True(YouTubeLinks.IsStream(track.Path)));
        Assert.NotNull(database.Music.Album(album)!.Cover);

        // Stream links are resolved once and reused until they expire.
        Assert.Equal("https://stream.example/AAAAAAAAAAA?expire=4102444800", await youtube.LocationAsync(tracks[0]));
        await youtube.LocationAsync(tracks[0]);
        Assert.Equal(1, backend.Resolved);

        await youtube.DownloadTrackAsync(tracks[1].Id);
        string single = database.Music.Track(tracks[1].Id)!.Path;
        Assert.Equal(Path.Combine(_temp.FullName, "downloads", "Yasunori Mitsuda - Chrono Trigger Original Soundtrack", "02 Main Theme.webm"), single);
        Assert.Equal(single, await youtube.LocationAsync(database.Music.Track(tracks[1].Id)!));

        var reports = new List<(int Done, int Total, double Current)>();
        int saved = await youtube.DownloadAlbumAsync(album, new SynchronousProgress<(int, int, double)>(reports.Add));
        Assert.Equal(1, saved);
        Assert.Contains((1, 1, 0d), reports);
        Assert.All(database.Music.Tracks(album), track => Assert.True(File.Exists(track.Path)));
        Assert.Equal(2, backend.Downloads);
    }

    [Fact]
    public async Task DownloadsOutsideTheMusicFolderAreRefused()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        var backend = new FakeBackend(Playlist) { Escape = Path.Combine(_temp.FullName, "elsewhere.webm") };
        File.WriteAllText(backend.Escape, "audio");
        var youtube = new YouTubeMusic(database.Music, backend, Path.Combine(_temp.FullName, "downloads"));
        long album = database.Music.Import(await youtube.ReadAsync("PLabcdefghij123"), MusicKind.Album);
        var track = database.Music.Tracks(album)[0];
        await Assert.ThrowsAsync<YouTubeException>(() => youtube.DownloadTrackAsync(track.Id));
        Assert.True(YouTubeLinks.IsStream(database.Music.Track(track.Id)!.Path));
    }

    [Fact]
    public void ToolArgumentsKeepTheBestAudioWithoutReencoding()
    {
        var download = YtDlpBackend.DownloadArguments("dQw4w9WgXcQ", @"C:\Music\01 Song");
        Assert.Contains("bestaudio/best", download);
        Assert.Contains(@"C:\Music\01 Song.%(ext)s", download);
        Assert.DoesNotContain("--extract-audio", download);
        Assert.Equal("https://www.youtube.com/watch?v=dQw4w9WgXcQ", download[^1]);
        Assert.Equal("--", download[^2]);
        Assert.Equal("--", YtDlpBackend.ReadArguments("https://www.youtube.com/playlist?list=PLabcdefghij123")[^2]);
        Assert.Contains("--get-url", YtDlpBackend.ResolveArguments("dQw4w9WgXcQ"));
    }

    [Fact]
    public void ChecksumsAndExpiriesAreRead()
    {
        string sums = "0000000000000000000000000000000000000000000000000000000000000001  yt-dlp\n" +
            "abcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcd  yt-dlp.exe\n";
        Assert.Equal("abcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcdefabcd", YtDlpBackend.ExpectedSum(sums, "yt-dlp.exe"));
        Assert.Null(YtDlpBackend.ExpectedSum(sums, "yt-dlp_x86.exe"));
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765000000), YouTubeMusic.Expiry("https://r1.googlevideo.com/videoplayback?expire=1765000000&id=x"));
        Assert.True(YouTubeMusic.Expiry("https://example.com/audio") > DateTimeOffset.UtcNow.AddHours(3));
        Assert.Equal("AC_DC_ Live", YouTubeMusic.SafeName("AC/DC: Live"));
        Assert.Equal("_", YouTubeMusic.SafeName(".."));
    }

    private sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    private sealed class FakeBackend(string json) : IYouTubeBackend
    {
        public int Resolved, Downloads;
        public string? Escape;
        public bool Available => true;
        public Task<string> ReadAsync(string url, CancellationToken cancellation) => Task.FromResult(json);

        public Task<string> ResolveAudioAsync(string videoId, CancellationToken cancellation)
        {
            Resolved++;
            return Task.FromResult($"https://stream.example/{videoId}?expire=4102444800");
        }

        public Task<string> DownloadAsync(string videoId, string target, IProgress<double>? progress, CancellationToken cancellation)
        {
            Downloads++;
            progress?.Report(1);
            if (Escape is not null)
                return Task.FromResult(Escape);
            File.WriteAllText(target + ".webm", videoId);
            return Task.FromResult(target + ".webm");
        }

        public Task<byte[]?> ImageAsync(string url, CancellationToken cancellation) => Task.FromResult<byte[]?>(Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
