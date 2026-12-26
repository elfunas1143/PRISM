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

    // ---- Soundtrack search and game associations --------------------------------------------------------------

    private const string AlbumSearch = """
        {"_type": "playlist", "entries": [
          {"_type": "url", "url": "https://music.youtube.com/browse/MPREb_OfficialAlbum1"},
          {"_type": "url", "url": "https://music.youtube.com/browse/MPREb_BrokenAlbum99"}]}
        """;
    private const string OfficialAlbum = """
        {"_type": "playlist", "id": "OLAK5uy_officialalbum0001", "title": "Album - Chrono Trigger Original Soundtrack",
         "webpage_url": "https://www.youtube.com/playlist?list=OLAK5uy_officialalbum0001",
         "thumbnails": [{"url": "https://i9.ytimg.com/cover.jpg", "width": 1200}],
         "entries": [{"id": "AAAAAAAAAAA", "title": "Prelude", "duration": 35, "channel": "Yasunori Mitsuda - Topic"},
                     {"id": "CCCCCCCCCCC", "title": "Main Theme", "duration": 153, "channel": "Yasunori Mitsuda - Topic"}]}
        """;
    private const string PlaylistSearch = """
        {"_type": "playlist", "entries": [
          {"_type": "url", "url": "https://www.youtube.com/playlist?list=PLfanmadeplaylist01", "title": "Chrono Trigger OST - Piano Arrangement", "channel": "Fan Pianist",
           "thumbnails": [{"url": "https://i.ytimg.com/fan.jpg", "width": 336}]},
          {"_type": "url", "url": "https://www.youtube.com/playlist?list=OLAK5uy_officialalbum0001", "title": "Chrono Trigger Original Soundtrack", "channel": "Somebody"},
          {"_type": "url", "url": "https://www.youtube.com/playlist?list=PLunrelatedcooking1", "title": "Cooking videos", "channel": "Chef"},
          {"_type": "url", "url": "https://www.youtube.com/watch?v=dQw4w9WgXcQ", "title": "A video, not a list"}]}
        """;

    private static FakeBackend SearchBackend()
    {
        var backend = new FakeBackend(Playlist);
        backend.Pages["https://music.youtube.com/search?"] = AlbumSearch;
        backend.Pages["https://www.youtube.com/results?"] = PlaylistSearch;
        backend.Pages["https://music.youtube.com/browse/MPREb_OfficialAlbum1"] = OfficialAlbum;
        backend.Pages["https://music.youtube.com/browse/MPREb_BrokenAlbum99"] = "not json";
        return backend;
    }

    [Fact]
    public void SearchesComeFromTheGameTitleEditionOriginalTitleAndFranchise()
    {
        var game = new GameEntry(1, GameSource.Rom, "chrono.sfc", "Chrono Trigger: Remastered", "SNES", "Deluxe");
        var queries = SoundtrackQueries.For(game, new GameDetails(OriginalTitle: "クロノ・トリガー", Franchise: "Chrono"));
        Assert.Equal("Chrono Trigger: Remastered original soundtrack", queries[0]);
        Assert.Contains("Chrono Trigger OST", queries.Select(query => query.Replace(": Remastered", "")));
        Assert.Contains("Chrono Trigger original soundtrack", queries);
        Assert.Contains("Chrono Trigger Deluxe soundtrack", queries);
        Assert.Contains("クロノ・トリガー サウンドトラック", queries);
        Assert.Equal(queries.Count, queries.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Equal("Halo", SoundtrackQueries.WithoutEdition("Halo (Game of the Year Edition)"));
        Assert.Equal(["arranged", "piano"], SoundtrackQueries.VariantsOf("Piano Arranged Collection").Order().ToArray());
    }

    [Fact]
    public async Task SearchFindsSeveralCandidatesAndRanksTheOfficialAlbumFirst()
    {
        var search = new SoundtrackSearch([new YouTubeSoundtrackProvider(SearchBackend())]);
        var found = await search.SearchAsync("Chrono Trigger original soundtrack", "Chrono Trigger");
        Assert.Equal(3, found.Count);
        var album = found[0];
        Assert.Equal(("Chrono Trigger Original Soundtrack", "Yasunori Mitsuda", SoundtrackSource.YouTubeMusicAlbum), (album.Title, album.Artist, album.Source));
        Assert.True(album.Official);
        Assert.Equal((2, 188_000L), (album.TrackCount!.Value, album.DurationMs!.Value));
        Assert.Equal("https://www.youtube.com/playlist?list=OLAK5uy_officialalbum0001", album.Url);
        Assert.Equal("https://i9.ytimg.com/cover.jpg", album.Thumbnail);
        var fan = found.Single(candidate => candidate.Artist == "Fan Pianist");
        Assert.False(fan.Official);
        Assert.Contains("piano", fan.Variants);
        Assert.Null(fan.TrackCount);
        Assert.Equal("Cooking videos", found[^1].Title);
        Assert.DoesNotContain(found, candidate => candidate.Url.Contains("watch", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EmptyFailingAndCancelledSearchesAreReported()
    {
        var empty = new FakeBackend(Playlist);
        Assert.Empty(await new SoundtrackSearch([new YouTubeSoundtrackProvider(empty)]).SearchAsync("nothing at all", "Nothing"));
        var offline = SearchBackend();
        offline.Offline = true;
        var error = await Assert.ThrowsAsync<YouTubeException>(() => new SoundtrackSearch([new YouTubeSoundtrackProvider(offline)]).SearchAsync("Chrono", "Chrono"));
        Assert.Contains("getaddrinfo", error.Message);
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            new SoundtrackSearch([new YouTubeSoundtrackProvider(SearchBackend())]).SearchAsync("Chrono", "Chrono", cancellation: cancel.Token));
        await Assert.ThrowsAsync<ArgumentException>(() => new SoundtrackSearch([new YouTubeSoundtrackProvider(SearchBackend())]).SearchAsync("  ", "Chrono"));
    }

    [Fact]
    public async Task ChosenSoundtracksAreReadImportedOnceAndAssociatedWithTheirGame()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://play.example.test/chrono", "Cloud", Title: "Chrono Trigger"));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://play.example.test/cross", "Cloud", Title: "Chrono Cross"));
        var games = database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id);
        var backend = SearchBackend();
        var provider = new YouTubeSoundtrackProvider(backend);
        var found = await new SoundtrackSearch([provider]).SearchAsync("Chrono Trigger OST", "Chrono Trigger");

        // The album was read during the search; the fan playlist is read only when chosen.
        int reads = backend.Reads;
        var official = await provider.ReadAsync(found[0], default);
        Assert.Equal(reads, backend.Reads);
        backend.Pages["https://www.youtube.com/playlist?list=PLfanmadeplaylist01"] = Playlist;
        var fan = await provider.ReadAsync(found.Single(candidate => candidate.Artist == "Fan Pianist"), default);
        Assert.Equal(".png", fan.EmbeddedExtension);

        long first = database.Music.Import(official with { Suggested = MusicKind.Game }, MusicKind.Game);
        long second = database.Music.Import(fan, MusicKind.Game);
        Assert.Equal(first, database.Music.Import(official, MusicKind.Game));
        Assert.Equal(2, database.Music.Tracks(first).Count);
        Assert.Equal(first, database.Music.AlbumsBySource([found[0].Url])[found[0].Url]);
        Assert.Equal("https://www.youtube.com/playlist?list=OLAK5uy_officialalbum0001", database.Music.SourceOf(first));

        database.Music.LinkGame(games["Chrono Trigger"], first);
        database.Music.LinkGame(games["Chrono Trigger"], second);
        database.Music.LinkGame(games["Chrono Trigger"], first);
        Assert.Equal([first, second], database.Music.GameAlbums(games["Chrono Trigger"]).Select(album => album.Id).ToArray());

        // Corrections: move one album to the right game and remove another association; albums stay in the library.
        database.Music.MoveGameLink(games["Chrono Trigger"], second, games["Chrono Cross"]);
        database.Music.UnlinkGame(games["Chrono Trigger"], first);
        var reopened = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        Assert.Empty(reopened.Music.GameAlbums(games["Chrono Trigger"]));
        Assert.Equal([second], reopened.Music.GameAlbums(games["Chrono Cross"]).Select(album => album.Id).ToArray());
        Assert.Equal([games["Chrono Cross"]], reopened.Music.AlbumGames(second).ToArray());
        Assert.NotNull(reopened.Music.Album(first));

        // Deleting the album from the library removes its associations too.
        reopened.Music.DeleteAlbum(second);
        Assert.Empty(reopened.Music.GameAlbums(games["Chrono Cross"]));
    }

    [Fact]
    public async Task DownloadedSongsPlayWithoutTheNetwork()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        var backend = new FakeBackend(Playlist);
        var youtube = new YouTubeMusic(database.Music, backend, Path.Combine(_temp.FullName, "downloads"));
        long album = database.Music.Import(await youtube.ReadAsync("PLabcdefghij123"), MusicKind.Game);
        await youtube.DownloadAlbumAsync(album);
        backend.Offline = true;
        foreach (var track in database.Music.Tracks(album))
            Assert.Equal(track.Path, await youtube.LocationAsync(track));
        var streamed = database.Music.Import(YouTubeMusic.Parse(OfficialAlbum, "https://music.youtube.com/browse/MPREb_OfficialAlbum1").Proposal, MusicKind.Game);
        await Assert.ThrowsAsync<YouTubeException>(() => youtube.LocationAsync(database.Music.Tracks(streamed)[0]));
    }

    [Fact]
    public async Task TheDownloadedPlaylistFollowsDownloadsAndTheirRemoval()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        var backend = new FakeBackend(Playlist);
        string downloads = Path.Combine(_temp.FullName, "downloads");
        var youtube = new YouTubeMusic(database.Music, backend, downloads);
        long album = database.Music.Import(await youtube.ReadAsync("PLabcdefghij123"), MusicKind.Game);
        var tracks = database.Music.Tracks(album);
        // A local album never counts as downloaded; streamed songs neither, until their file is saved.
        string local = Path.Combine(_temp.FullName, "local", "01 Song.mp3");
        Directory.CreateDirectory(Path.GetDirectoryName(local)!);
        File.WriteAllText(local, "audio");
        database.Music.Import(new MusicAlbumProposal(Path.GetDirectoryName(local)!, "Local", "", "", "", MusicKind.Album,
            [new MusicTrackProposal(local, "Song", "", 1, 1, 1000)], null, null, null, null), MusicKind.Album);
        Assert.Empty(database.Music.DownloadedTracks());
        Assert.Equal(tracks.Count, database.Music.StreamingTracksByAlbum()[album]);
        Assert.Equal("AAAAAAAAAAA", database.Music.TrackSource(tracks[0].Id));

        await youtube.DownloadTrackAsync(tracks[1].Id);
        Assert.Equal([tracks[1].Id], database.Music.DownloadedTracks().Select(track => track.Id));
        Assert.True(MusicStore.IsOffline(database.Music.Track(tracks[1].Id)!));
        await youtube.DownloadAlbumAsync(album);
        Assert.Equal(tracks.Select(track => track.Id), database.Music.DownloadedTracks().Select(track => track.Id));
        Assert.False(database.Music.StreamingTracksByAlbum().ContainsKey(album));

        // Removing a download deletes the file in the launcher's folder and the song streams again.
        string file = database.Music.Track(tracks[0].Id)!.Path;
        Assert.True(youtube.RemoveDownload(tracks[0].Id));
        Assert.False(File.Exists(file));
        Assert.Equal(YouTubeLinks.TrackPath("AAAAAAAAAAA"), database.Music.Track(tracks[0].Id)!.Path);
        Assert.DoesNotContain(tracks[0].Id, database.Music.DownloadedTracks().Select(track => track.Id));
        Assert.False(youtube.RemoveDownload(tracks[0].Id));
        // A file outside the launcher's download folder is never deleted.
        var outside = database.Music.Tracks(database.Music.Albums(MusicSection.Albums).Single().Id).Single();
        Assert.False(youtube.RemoveDownload(outside.Id));
        Assert.True(File.Exists(local));
    }

    [Fact]
    public void ChecksumFilesOfBothLayoutsAreRead()
    {
        Assert.Equal("CBA84B26E0DF5AE7F74FC66B86A95B866872A86292EBD84FA1E959927EDD93BF", YtDlpBackend.FirstSum(
            "\r\nAlgorithm : SHA256\r\nHash      : CBA84B26E0DF5AE7F74FC66B86A95B866872A86292EBD84FA1E959927EDD93BF\r\nPath      : deno.zip\r\n"));
        Assert.Equal(new string('a', 64), YtDlpBackend.FirstSum(new string('a', 64) + "  deno.zip"));
        Assert.Null(YtDlpBackend.FirstSum("no sum here"));
        Assert.Contains("--playlist-items", YtDlpBackend.ListArguments("https://music.youtube.com/search?q=x#albums", 6));
        Assert.Equal("1:50", YtDlpBackend.ListArguments("u", 500)[5]);
        Assert.True(YouTubeLinks.TryNormalize("https://music.youtube.com/browse/MPREb_OfficialAlbum1", out string album));
        Assert.Equal("https://music.youtube.com/browse/MPREb_OfficialAlbum1", album);
    }

    private sealed class SynchronousProgress<T>(Action<T> report) : IProgress<T>
    {
        public void Report(T value) => report(value);
    }

    // ---- Soundtracks by game and console, music search, game suggestions -----------------------------------------

    [Fact]
    public async Task TheConsoleIsSearchedTooAndListsNamingItRankHigher()
    {
        Assert.Equal("PlayStation 2", SoundtrackPlatforms.QueryName("PlayStation 2"));
        Assert.Equal("", SoundtrackPlatforms.QueryName("PC"));
        Assert.Equal("", SoundtrackPlatforms.QueryName("Microsoft Windows"));
        Assert.Equal("", SoundtrackPlatforms.QueryName(""));
        Assert.True(SoundtrackPlatforms.Matches("Persona 5 OST (PS3)", "PlayStation 3"));
        Assert.True(SoundtrackPlatforms.Matches("Persona 5 PlayStation 3 Soundtrack", "PS3"));
        Assert.False(SoundtrackPlatforms.Matches("Castlevania Game Boy Advance soundtrack", "PlayStation 2"));
        Assert.Null(SoundtrackPlatforms.Matches("Persona 5 Original Soundtrack", "PlayStation 3"));
        // Words that are also consoles' nicknames are not read as consoles.
        Assert.Null(SoundtrackPlatforms.Matches("Switch on the lights OST", "PlayStation 3"));

        var backend = SearchBackend();
        var found = await new SoundtrackSearch([new YouTubeSoundtrackProvider(backend)]).SearchAsync("Chrono Trigger original soundtrack", "Chrono Trigger", platform: "SNES");
        Assert.Contains(backend.Lists, url => url.Contains("Chrono%20Trigger%20SNES%20OST", StringComparison.Ordinal));
        Assert.Equal(3, found.Count);
        Assert.Equal(found.Count, found.Select(candidate => candidate.Url).Distinct().Count());
        // Both searches list the same two albums; each is read only once.
        Assert.Equal(2, backend.Reads);

        var plain = new SoundtrackCandidate("https://www.youtube.com/playlist?list=PLplain00001", "Chrono Trigger OST", "", SoundtrackSource.YouTubePlaylist, null);
        var same = plain with { Url = "https://www.youtube.com/playlist?list=PLsnes000001", Title = "Chrono Trigger OST (SNES)" };
        var other = plain with { Url = "https://www.youtube.com/playlist?list=PLds00000001", Title = "Chrono Trigger OST (Nintendo DS)" };
        Assert.True(SoundtrackSearch.Score(same, "Chrono Trigger", "SNES") > SoundtrackSearch.Score(plain, "Chrono Trigger", "SNES"));
        Assert.True(SoundtrackSearch.Score(plain, "Chrono Trigger", "SNES") > SoundtrackSearch.Score(other, "Chrono Trigger", "SNES"));
        Assert.Equal(SoundtrackSearch.Score(same, "Chrono Trigger"), SoundtrackSearch.Score(other, "Chrono Trigger"));
    }

    [Fact]
    public async Task MusicIsSearchedBySongAlbumOrArtistWithAlbumsFirst()
    {
        var backend = SearchBackend();
        var found = await new SoundtrackSearch([new YouTubeSoundtrackProvider(backend)]).SearchMusicAsync("Yasunori Mitsuda");
        Assert.Equal(3, found.Count);
        Assert.Equal((SoundtrackSource.YouTubeMusicAlbum, true), (found[0].Source, found[0].Official));
        Assert.Single(backend.Lists, url => url.StartsWith("https://music.youtube.com/search?q=Yasunori%20Mitsuda", StringComparison.Ordinal));
        await Assert.ThrowsAsync<ArgumentException>(() => new SoundtrackSearch([new YouTubeSoundtrackProvider(SearchBackend())]).SearchMusicAsync(" "));
    }

    private const string WikidataSearch = """
        {"search": [
          {"id": "Q15225985", "label": "Persona 5", "description": "videojuego de 2016"},
          {"id": "Q119857452", "label": "Persona 5", "description": "video game series"},
          {"id": "Q48569833", "label": "Persona 5: The Animation", "description": "Serie de anime."},
          {"id": "Q63385672", "label": "Persona 5 Royal", "description": "videojuego de 2020, versión mejorada de Persona 5"},
          {"id": "Q15225985", "label": "Persona 5 (again)"},
          {"id": "P31", "label": "not an item"}]}
        """;
    private const string WikidataPlatformStatements = """
        {"P400": [
          {"rank": "normal", "property": {"id": "P400"}, "value": {"type": "value", "content": "Q5014725"}},
          {"rank": "deprecated", "property": {"id": "P400"}, "value": {"type": "value", "content": "Q8079"}},
          {"rank": "normal", "property": {"id": "P400"}, "value": {"type": "somevalue"}},
          {"rank": "normal", "property": {"id": "P400"}, "value": {"type": "value", "content": "Q1406"}},
          {"rank": "preferred", "property": {"id": "P400"}, "value": {"type": "value", "content": "Q5014725"}}]}
        """;
    private const string WikidataLabels = """
        {"entities": {
          "Q5014725": {"labels": {"es": {"value": "PlayStation 4"}, "mul": {"value": "PlayStation 4"}}},
          "Q1406": {"labels": {"mul": {"value": "Microsoft Windows"}}},
          "Q10683": {"labels": {"en": {"value": "PlayStation 3"}}},
          "Q14116": {"labels": {"es": {"value": "macOS"}}},
          "Q999": {"labels": {}}}}
        """;

    [Fact]
    public void GameSuggestionsComeOncePerConsoleInTheSearchOrder()
    {
        var items = WikidataGameReleases.ParseSearch(WikidataSearch);
        Assert.Equal(["Q15225985", "Q119857452", "Q48569833", "Q63385672"], items.Select(item => item.Id).ToArray());
        // Series, franchises and anime are not games; results without a description are checked by their platforms.
        Assert.Equal(["Q15225985", "Q63385672"], items.Where(item => WikidataGameReleases.MayBeGame(item.Description)).Select(item => item.Id).ToArray());
        Assert.True(WikidataGameReleases.MayBeGame(""));
        Assert.Equal(["Q5014725", "Q1406"], WikidataGameReleases.ParsePlatformIds(WikidataPlatformStatements).ToArray());
        Assert.Empty(WikidataGameReleases.ParsePlatformIds("{}"));
        var names = WikidataGameReleases.ParseLabels(WikidataLabels, "es");
        Assert.Equal(("PlayStation 4", "Microsoft Windows", "PlayStation 3"), (names["Q5014725"], names["Q1406"], names["Q10683"]));
        Assert.False(names.ContainsKey("Q999"));
        Assert.Equal(("2016", "2020", ""), (WikidataGameReleases.YearOf("videojuego de 2016"), WikidataGameReleases.YearOf("2020 video game, remake of a 1996 one"),
            WikidataGameReleases.YearOf("game")));

        var games = items.Where(item => WikidataGameReleases.MayBeGame(item.Description)).ToArray();
        var platforms = new Dictionary<string, IReadOnlyList<string>>
        {
            ["Q15225985"] = ["Q10683", "Q5014725"],
            ["Q63385672"] = ["Q5014725", "Q1406", "Q14116", "Q999"]
        };
        var releases = WikidataGameReleases.Releases(games, platforms, names);
        // The unnamed platform is dropped and the PC's systems become one «PC».
        Assert.Equal(["Persona 5 · PlayStation 3 · 2016", "Persona 5 · PlayStation 4 · 2016", "Persona 5 Royal · PlayStation 4 · 2020", "Persona 5 Royal · PC · 2020"],
            releases.Select(release => $"{release.Title} · {release.Platform} · {release.Year}").ToArray());
        Assert.Empty(WikidataGameReleases.Releases(games, new Dictionary<string, IReadOnlyList<string>>(), names));
        Assert.Empty(WikidataGameReleases.ParseSearch("""{"error": "x"}"""));
    }

    [Fact]
    public void ExternalSoundtracksSuggestFilmsSeriesAnimeAndOtherWorksByTheirDescription()
    {
        var items = new WikidataGameReleases.SearchItem[]
        {
            new("Q1", "Akira", "película de animación japonesa de 1988"),
            new("Q2", "Akira", "anime film by Katsuhiro Otomo"),
            new("Q3", "Breaking Bad", "serie de televisión estadounidense"),
            new("Q4", "Akira", "videojuego de 1988"),
            new("Q5", "Akira", "página de desambiguación de Wikimedia"),
            new("Q6", "Cats", "musical de Andrew Lloyd Webber"),
            new("Q7", "Star Wars", "serie de películas"),
            new("Q8", "Cowboy Bebop", "serie de anime de 1998")
        };
        Assert.Equal(["Q1", "Q2"], WikidataGameReleases.Works(items, MusicKind.Movie).Select(work => work.Id));
        Assert.Equal(["Q3"], WikidataGameReleases.Works(items, MusicKind.Series).Select(work => work.Id));
        Assert.Equal(["Q1", "Q2", "Q8"], WikidataGameReleases.Works(items, MusicKind.Anime).Select(work => work.Id));
        Assert.Equal(["Q1", "Q2", "Q3", "Q6", "Q7", "Q8"], WikidataGameReleases.Works(items, MusicKind.OtherMedia).Select(work => work.Id));
        var film = WikidataGameReleases.Works(items, MusicKind.Movie).First();
        Assert.Equal(("", "1988"), (film.Platform, film.Year));
    }

    [Fact]
    public void GamePictureComesFromTheArticleCoverElseTheCommonsImageOrLogo()
    {
        Assert.Equal("Alien: Isolation", WikidataGameReleases.ParseSitelink(
            """{"entities":{"Q1":{"sitelinks":{"enwiki":{"site":"enwiki","title":"Alien: Isolation"}}}}}""", "enwiki"));
        Assert.Equal("", WikidataGameReleases.ParseSitelink("""{"entities":{"Q1":{"sitelinks":{}}}}""", "enwiki"));
        Assert.Equal("Alien_Isolation.jpg", WikidataGameReleases.ParsePageImage(
            """{"query":{"pages":[{"title":"Alien: Isolation","pageprops":{"page_image":"Alien_Isolation.jpg"}}]}}"""));
        Assert.Equal("", WikidataGameReleases.ParsePageImage("""{"query":{"pages":[{"title":"Minecraft"}]}}"""));
        Assert.Equal("Minecraft Logo.png", WikidataGameReleases.ParseCommonsFile(
            """{"P154":[{"rank":"deprecated","value":{"type":"value","content":"Old.png"}},{"rank":"normal","value":{"type":"value","content":"Minecraft Logo.png"}}]}""", "P154"));
        Assert.Equal("", WikidataGameReleases.ParseCommonsFile("{}", "P18"));
        Assert.Equal("https://upload.wikimedia.org/a.jpg", WikidataGameReleases.ParseThumbnail(
            """{"query":{"pages":[{"imageinfo":[{"thumburl":"https://upload.wikimedia.org/a.jpg"}]}]}}"""));
        Assert.Equal("", WikidataGameReleases.ParseThumbnail("""{"query":{"pages":[{"missing":true}]}}"""));
    }

    [Fact]
    public void SoundtracksRememberTheirGameAndConsole()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "games.sqlite"));
        MusicAlbumProposal Proposal(string list, string title, string? game, string? platform) => new($"https://www.youtube.com/playlist?list={list}", title, "Composer", "", "",
            MusicKind.Game, [new MusicTrackProposal($"youtube:{list[..11]}", "Theme", "", 1, 1, 1000)], null, null, null, null, GameTitle: game, GamePlatform: platform);
        long ps2 = database.Music.Import(Proposal("PLps2versionaa", "Game OST (PS2)", "Shadow Hearts", "PlayStation 2"), MusicKind.Game);
        long gb = database.Music.Import(Proposal("PLgbversionbbb", "Game OST (GB)", "SHADOW HEARTS", "Game Boy"), MusicKind.Game);
        long plain = database.Music.Import(Proposal("PLnogamecccccc", "Some OST", null, "Ignored"), MusicKind.Game);
        Assert.Equal(("Shadow Hearts", "PlayStation 2"), (database.Music.Album(ps2)!.GameTitle, database.Music.Album(ps2)!.GamePlatform));
        Assert.Equal(database.Music.Album(ps2)!.GameKey, database.Music.Album(gb)!.GameKey);
        Assert.Equal((null, null), (database.Music.Album(plain)!.GameTitle, database.Music.Album(plain)!.GamePlatform));

        // Importing the same list again without a game keeps the game it had; the editor can change or clear it.
        Assert.Equal(ps2, database.Music.Import(Proposal("PLps2versionaa", "Game OST (PS2)", null, null), MusicKind.Game));
        Assert.Equal("Shadow Hearts", database.Music.Album(ps2)!.GameTitle);
        database.Music.SetGame(gb, "  ", "Game Boy");
        Assert.Equal((null, null), (database.Music.Album(gb)!.GameTitle, database.Music.Album(gb)!.GamePlatform));
        database.Music.SetGame(gb, "Shadow Hearts", " ");
        Assert.Equal(("Shadow Hearts", null), (database.Music.Album(gb)!.GameTitle, database.Music.Album(gb)!.GamePlatform));
        Assert.Null(MusicStore.GameKey("  "));
    }

    [Fact]
    public void SoundtracksAlreadyAssociatedWithAGameTakeItsTitleAndPlatform()
    {
        string path = Path.Combine(_temp.FullName, "older.sqlite");
        {
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False;Foreign Keys=True");
            connection.Open();
            using (var transaction = connection.BeginTransaction(deferred: false))
            {
                // Version 45 adds game_title and game_platform and fills them from game_soundtracks.
                LauncherDatabase.Migrate(connection, transaction, 44);
                transaction.Commit();
            }
            using var rows = new Microsoft.Data.Sqlite.SqliteCommand("""
                INSERT INTO games(id, source, location, location_key, title, title_key, platform, platform_key, edition, edition_key)
                    VALUES(7, 2, 'C:/sh.iso', 'c:/sh.iso', 'Shadow Hearts', 'shadow hearts', 'PlayStation 2', 'playstation2', '', '');
                INSERT INTO music_albums(id, title, kind, added) VALUES(1, 'Linked OST', 0, 1), (2, 'Lonely OST', 0, 1), (3, 'Linked album', 5, 1);
                INSERT INTO game_soundtracks(game_id, album_id, added) VALUES(7, 1, 1), (7, 3, 1);
                """, connection);
            rows.ExecuteNonQuery();
        }
        var database = new LauncherDatabase(path);
        Assert.Equal(("Shadow Hearts", "PlayStation 2"), (database.Music.Album(1)!.GameTitle, database.Music.Album(1)!.GamePlatform));
        Assert.Null(database.Music.Album(2)!.GameTitle);
        Assert.Null(database.Music.Album(3)!.GameTitle);
    }

    private sealed class FakeBackend(string json) : IYouTubeBackend
    {
        public int Resolved, Downloads;
        public string? Escape;
        public bool Available => true;
        public Dictionary<string, string> Pages { get; } = new(StringComparer.Ordinal);
        public bool Offline;
        public int Reads;

        public Task<string> ReadAsync(string url, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            Reads++;
            if (Offline)
                throw new YouTubeException("ERROR: Unable to download API page: [Errno 11001] getaddrinfo failed");
            return Task.FromResult(Pages.TryGetValue(url, out string? page) ? page : json);
        }

        public List<string> Lists { get; } = [];

        public Task<string> ListAsync(string url, int limit, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            Lists.Add(url);
            if (Offline)
                throw new YouTubeException("ERROR: Unable to download API page: [Errno 11001] getaddrinfo failed");
            foreach (var (prefix, page) in Pages)
                if (url.StartsWith(prefix, StringComparison.Ordinal))
                    return Task.FromResult(page);
            return Task.FromResult("""{"_type": "playlist", "entries": []}""");
        }

        public Task<string> ResolveAudioAsync(string videoId, CancellationToken cancellation)
        {
            if (Offline)
                throw new YouTubeException("ERROR: Unable to download webpage: [Errno 11001] getaddrinfo failed");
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

        public Task<VideoStreams> ResolveVideoAsync(string videoId, int maxHeight, CancellationToken cancellation) =>
            Offline ? throw new YouTubeException("ERROR: Unable to download webpage: [Errno 11001] getaddrinfo failed")
                : Task.FromResult(new VideoStreams($"https://video.example/{videoId}?h={maxHeight}", $"https://audio.example/{videoId}", maxHeight));

        public Task<VideoStreams> DownloadVideoAsync(string videoId, string target, int maxHeight, IProgress<double>? progress, CancellationToken cancellation)
        {
            Downloads++;
            File.WriteAllText(target + ".video.mp4", videoId);
            File.WriteAllText(target + ".audio.m4a", videoId);
            progress?.Report(1);
            return Task.FromResult(new VideoStreams(target + ".video.mp4", target + ".audio.m4a", maxHeight));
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
