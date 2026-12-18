using System.Net;
using ProjectLauncher.Core;
using Xunit;
using Xunit.Abstractions;

namespace ProjectLauncher.Tests;

/// <summary>
/// The album artwork providers with controlled answers: identification, formats, classification of the parts, the
/// error outcomes, retries, the ranking, the automatic search and the manual choices that it keeps.
/// </summary>
[Collection("ProviderHealth")]
public sealed class MusicArtworkTests : IDisposable
{
    private const string Group = "aa997ea0-2936-40bd-884d-3af8a0e064dc";
    private const string Vinyl = "00000000-0000-0000-0000-00000000000a";
    private const string Cd = "00000000-0000-0000-0000-00000000000c";
    private const string Digital = "00000000-0000-0000-0000-00000000000d";
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-music-art-");

    public MusicArtworkTests() => ProviderHealth.Reset();

    [Theory]
    [InlineData("Random Access Memories", "Random Access Memories", 100)]
    [InlineData("Abbey Road", "Abbey Road (Remastered 2019)", 90)]
    [InlineData("Persona 3 Reload Original Soundtrack", "PERSONA3 RELOAD ORIGINAL SOUNDTRACK", 100)]
    [InlineData("Persona 5 Original Soundtrack", "Persona 3 Original Soundtrack", 0)]
    [InlineData("Persona 5 Original Soundtrack", "Persona 5 Royal Original Soundtrack", 0)]
    [InlineData("NieR:Automata Original Soundtrack", "NieR:Automata Original Soundtrack HACKING COMPILATION", 0)]
    [InlineData("The Dark Side of the Moon", "Wish You Were Here", 0)]
    [InlineData("Silent Hill 2 Original Soundtrack", "Silent Hill 2 Original Soundtracks", 90)]
    [InlineData("Random Access Memories", "Random Access Memories (10th Anniversary Edition)", 90)]
    [InlineData("The Legend of Zelda: Breath of the Wild Original Soundtrack", "The Legend of Zelda: Breath of the Wild (Covers, Vol. 3)", 0)]
    [InlineData("Random Access Memories", "Random Access Memories (Drumless Edition)", 0)]
    public void TitlesOfOtherAlbumsDoNotMatch(string wanted, string found, int expected) => Assert.Equal(expected, MusicMatch.Title(wanted, found));

    [Theory]
    [InlineData("12\" Vinyl", MusicFormat.Vinyl)]
    [InlineData("Enhanced CD", MusicFormat.Cd)]
    [InlineData("Digital Media", MusicFormat.Digital)]
    [InlineData("Cassette", MusicFormat.OtherPhysical)]
    [InlineData("", MusicFormat.Unknown)]
    public void FormatsAreRecognised(string format, MusicFormat expected) => Assert.Equal(expected, MusicFormats.Classify(format));

    [Fact]
    public void AnEditionMixingVinylAndCdIsNeitherAndRankingPutsFormatBeforeProvider()
    {
        Assert.Equal(MusicFormat.OtherPhysical, MusicFormats.Of(["12\" Vinyl", "CD"]));
        Assert.Equal(MusicFormat.Vinyl, MusicFormats.Of(["12\" Vinyl", "12\" Vinyl"]));
        ArtworkCandidate Item(string provider, MusicFormat format, bool review = false) =>
            new(provider, provider + format, new Uri($"https://x.test/{provider}{format}t"), new Uri($"https://x.test/{provider}{format}"), 0, 0, "", null)
            { Format = format, Match = 100, Review = review };
        var ranked = MusicArtworkPriority.Rank([Item("discogs", MusicFormat.Cd), Item("musicbrainz", MusicFormat.Vinyl),
            Item("discogs", MusicFormat.Vinyl, review: true), Item("itunes", MusicFormat.Digital), Item("bing", MusicFormat.Vinyl)],
            MusicArtworkPriority.Default(MusicArt.Cover));
        // A vinyl front of the Cover Art Archive beats a CD front of Discogs; what needs review goes last.
        Assert.Equal(["musicbrainzVinyl", "discogsCd", "itunesDigital"], ranked.Take(3).Select(item => item.Title));
        Assert.All(ranked.Skip(3), item => Assert.True(MusicArtworkPriority.NeedsReview(item)));
    }

    [Fact]
    public async Task MusicBrainzIdentifiesTheAlbumAndTheArchiveGivesEachPartFromTheRightEdition()
    {
        var calls = new List<string>();
        using var client = new HttpClient(new Routes(request =>
        {
            var uri = request.RequestUri!;
            calls.Add(uri.AbsolutePath);
            if (uri.AbsolutePath == "/ws/2/release-group/")
                return Json($$$"""
{"release-groups":[{"id":"{{{Group}}}","score":100,"title":"Random Access Memories","artist-credit":[{"name":"Daft Punk"}]},
                    {"id":"00000000-0000-0000-0000-0000000000ff","score":90,"title":"Random Access Memories: The Collaborators","artist-credit":[{"name":"Daft Punk"}]}]}
""");
            if (uri.AbsolutePath == "/ws/2/release")
            {
                if (!uri.Query.Contains($"release-group={Group}", StringComparison.Ordinal))
                    return Json("""{"releases":[]}""");
                return Json($$$"""
{"releases":[
                    {"id":"{{{Cd}}}","title":"Random Access Memories","country":"JP","date":"2013-05-22","media":[{"format":"CD"}],"cover-art-archive":{"artwork":true,"front":true,"back":true,"count":3}},
                    {"id":"{{{Vinyl}}}","title":"Random Access Memories","country":"DE","date":"2013-05-17","disambiguation":"gatefold","media":[{"format":"12\" Vinyl"},{"format":"12\" Vinyl"}],"cover-art-archive":{"artwork":true,"front":true,"back":false,"count":3}},
                    {"id":"{{{Digital}}}","title":"Random Access Memories","country":"XW","media":[{"format":"Digital Media"}],"cover-art-archive":{"artwork":true,"front":true,"back":false,"count":1}},
                    {"id":"00000000-0000-0000-0000-0000000000ee","title":"Random Access Memories","media":[{"format":"CD"}],"cover-art-archive":{"artwork":false,"front":false,"back":false,"count":0}}]}
""");
            }
            if (uri.AbsolutePath.EndsWith(Vinyl, StringComparison.Ordinal))
                return Json("""
{"images":[
                    {"front":true,"back":false,"types":["Front"],"image":"http://coverartarchive.org/release/v/1.jpg","thumbnails":{"500":"http://coverartarchive.org/release/v/1-500.jpg","1200":"http://coverartarchive.org/release/v/1-1200.jpg"}},
                    {"front":false,"back":false,"types":["Medium"],"comment":"Side A","image":"https://coverartarchive.org/release/v/2.jpg","thumbnails":{}},
                    {"front":false,"back":false,"types":["Booklet"],"image":"https://coverartarchive.org/release/v/3.jpg","thumbnails":{}}]}
""");
            if (uri.AbsolutePath.EndsWith(Cd, StringComparison.Ordinal))
                return Json("""
{"images":[
                    {"front":true,"back":false,"types":["Front"],"image":"https://coverartarchive.org/release/c/1.jpg","thumbnails":{}},
                    {"front":false,"back":true,"types":["Back"],"image":"https://coverartarchive.org/release/c/2.jpg","thumbnails":{}},
                    {"front":false,"back":false,"types":["Medium"],"image":"https://coverartarchive.org/release/c/3.jpg","thumbnails":{}}]}
""");
            if (uri.AbsolutePath.EndsWith(Digital, StringComparison.Ordinal))
                return Json("""{"images":[{"front":true,"types":["Front"],"image":"https://coverartarchive.org/release/d/1.jpg","thumbnails":{}}]}""");
            return (HttpStatusCode.NotFound, new StringContent(""));
        }));
        var provider = ArtworkProviders.Find("musicbrainz")!;
        var query = new ArtworkQuery("Random Access Memories", Artist: "Daft Punk");

        var covers = await ArtworkProviders.SearchAsync(client, [provider], query, ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal(["/release/v/1-1200.jpg", "/release/c/1.jpg", "/release/d/1.jpg"], covers.Candidates.Select(item => item.Image.AbsolutePath));
        var first = covers.Candidates[0];
        Assert.Equal((MusicFormat.Vinyl, "DE", "2013", "gatefold", "Daft Punk"), (first.Format, first.Region, first.Year, first.Edition, first.Artist));
        // The identification is reused by the other parts: one search, the editions browsed once.
        var backs = await ArtworkProviders.SearchAsync(client, [provider], query, ArtworkRequest.ForAlbum(MusicArt.Back), _ => null);
        Assert.Equal("/release/c/2.jpg", Assert.Single(backs.Candidates).Image.AbsolutePath);
        Assert.Equal(MusicFormat.Cd, backs.Candidates[0].Format);
        var records = await ArtworkProviders.SearchAsync(client, [provider], query, ArtworkRequest.ForAlbum(MusicArt.Vinyl), _ => null);
        // The CD's «Medium» is the CD: never offered as the record.
        Assert.Equal("/release/v/2.jpg", Assert.Single(records.Candidates).Image.AbsolutePath);
        Assert.Equal(1, calls.Count(path => path == "/ws/2/release-group/"));
        // The collaborators' album is another one: not browsed.
        Assert.Equal(1, calls.Count(path => path == "/ws/2/release"));
        // The edition without artwork is never opened.
        Assert.DoesNotContain(calls, path => path.EndsWith("0000000000ee", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OutcomesTellAlbumNotFoundFromAlbumWithoutImages()
    {
        using var unknown = new HttpClient(new Routes(_ => Json("""{"release-groups":[]}""")));
        var notFound = await ArtworkProviders.SearchAsync(unknown, [ArtworkProviders.Find("musicbrainz")!], new ArtworkQuery("Nothing at all"),
            ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal(ProviderOutcomeKind.AlbumNotFound, Assert.Single(notFound.Outcomes).Kind);

        using var bare = new HttpClient(new Routes(request => request.RequestUri!.AbsolutePath == "/ws/2/release-group/"
            ? Json($$$"""{"release-groups":[{"id":"{{{Group}}}","score":100,"title":"Bare"}]}""")
            : request.RequestUri.AbsolutePath == "/ws/2/release"
                ? Json($$$"""{"releases":[{"id":"{{{Cd}}}","media":[{"format":"CD"}],"cover-art-archive":{"artwork":false,"count":0}}]}""")
                : (HttpStatusCode.NotFound, new StringContent(""))));
        var empty = await ArtworkProviders.SearchAsync(bare, [ArtworkProviders.Find("musicbrainz")!], new ArtworkQuery("Bare"),
            ArtworkRequest.ForAlbum(MusicArt.Back), _ => null);
        Assert.Equal(ProviderOutcomeKind.NoImages, Assert.Single(empty.Outcomes).Kind);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, true, ProviderOutcomeKind.Throttled)]
    [InlineData(HttpStatusCode.ServiceUnavailable, true, ProviderOutcomeKind.Throttled)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false, ProviderOutcomeKind.Unavailable)]
    [InlineData(HttpStatusCode.BadGateway, false, ProviderOutcomeKind.Unavailable)]
    [InlineData(HttpStatusCode.GatewayTimeout, false, ProviderOutcomeKind.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, false, ProviderOutcomeKind.Unavailable)]
    [InlineData(HttpStatusCode.Forbidden, false, ProviderOutcomeKind.Rejected)]
    public async Task EachHttpErrorHasItsOwnOutcome(HttpStatusCode status, bool retryAfter, ProviderOutcomeKind expected)
    {
        int calls = 0;
        using var client = new HttpClient(new Routes(_ =>
        {
            calls++;
            return (status, new StringContent("{}"));
        }, retryAfter ? TimeSpan.FromMilliseconds(1) : null));
        var result = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("deezer")!], new ArtworkQuery("Album"),
            ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal(expected, Assert.Single(result.Outcomes).Kind);
        // Pauses and server errors are retried; a refusal is not.
        Assert.Equal(expected == ProviderOutcomeKind.Rejected ? 1 : 3, calls);
        Assert.Empty(result.Candidates);
    }

    [Fact]
    public async Task ABusyMusicBrainzIsRetriedHonouringRetryAfterAndThenWorks()
    {
        int searches = 0;
        using var client = new HttpClient(new Routes(request =>
        {
            if (request.RequestUri!.AbsolutePath == "/ws/2/release-group/")
                return ++searches < 3 ? (HttpStatusCode.ServiceUnavailable, new StringContent("""{"error":"busy"}"""))
                    : Json($$$"""{"release-groups":[{"id":"{{{Group}}}","score":100,"title":"Busy album"}]}""");
            if (request.RequestUri.AbsolutePath == "/ws/2/release")
                return Json($$$"""{"releases":[{"id":"{{{Cd}}}","media":[{"format":"CD"}],"cover-art-archive":{"artwork":true,"front":true,"count":1}}]}""");
            return Json("""{"images":[{"front":true,"image":"https://coverartarchive.org/f.jpg"}]}""");
        }, TimeSpan.FromSeconds(1)));
        var result = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("musicbrainz")!], new ArtworkQuery("Busy album"),
            ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal(3, searches);
        Assert.Equal(ProviderOutcomeKind.Found, Assert.Single(result.Outcomes).Kind);
    }

    [Fact]
    public async Task AFailingProviderRecoversByItselfAndDoesNotStopTheOthers()
    {
        bool down = true;
        using var client = new HttpClient(new Routes(request => request.RequestUri!.Host switch
        {
            "api.deezer.com" when down => (HttpStatusCode.BadGateway, new StringContent("")),
            "api.deezer.com" => Json("""{"data":[{"title":"Album","artist":{"name":"Band"},"cover_xl":"https://cdn-images.dzcdn.net/images/cover/x/1000x1000.jpg","cover_medium":"https://cdn-images.dzcdn.net/images/cover/x/250x250.jpg"}]}"""),
            "itunes.apple.com" => Json("""{"results":[{"collectionName":"Album","artistName":"Band","artworkUrl100":"https://is1-ssl.mzstatic.com/image/thumb/a/b.jpg/100x100bb.jpg","releaseDate":"2001-02-03T00:00:00Z","country":"USA"}]}"""),
            _ => (HttpStatusCode.NotFound, new StringContent(""))
        }));
        var providers = new[] { ArtworkProviders.Find("deezer")!, ArtworkProviders.Find("itunes")! };
        var query = new ArtworkQuery("Album", Artist: "Band");
        var choice = await MusicArtworkAutomatic.FindAsync(client, providers, query, MusicArt.Cover, _ => null);
        Assert.Equal("itunes", choice.Candidate!.Provider);
        Assert.Equal("/image/thumb/a/b.jpg/3000x3000bb.jpg", choice.Candidate.Image.AbsolutePath);
        Assert.Equal((MusicFormat.Digital, "2001", "USA"), (choice.Candidate.Format, choice.Candidate.Year, choice.Candidate.Region));
        Assert.Equal(ProviderOutcomeKind.Unavailable, choice.Outcomes.Single(outcome => outcome.Provider == "deezer").Kind);
        // The automatic search leaves it alone for a while; the manual search still tries, and finds it working again.
        Assert.NotNull(ProviderHealth.WaitingUntil("deezer"));
        down = false;
        var skipped = await MusicArtworkAutomatic.FindAsync(client, providers, query with { Title = "Album " }, MusicArt.Cover, _ => null);
        Assert.Equal(ProviderOutcomeKind.Unavailable, skipped.Outcomes.Single(outcome => outcome.Provider == "deezer").Kind);
        var manual = await ArtworkProviders.SearchAsync(client, [providers[0]], query with { Title = "Album  " }, ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal(ProviderOutcomeKind.Found, Assert.Single(manual.Outcomes).Kind);
        Assert.Null(ProviderHealth.WaitingUntil("deezer"));
    }

    [Fact]
    public async Task CredentialsMissingOrRefusedAreToldApartAndKeysNeverReachTheLog()
    {
        var log = new List<string>();
        ArtworkProviders.Diagnostics = log.Add;
        try
        {
            using var client = new HttpClient(new Routes(request => request.RequestUri!.Host == "musicbrainz.org"
                ? Json($$$"""{"release-groups":[{"id":"{{{Group}}}","score":100,"title":"Album"}]}""")
                : request.RequestUri.Host == "webservice.fanart.tv" ? (HttpStatusCode.Unauthorized, new StringContent("""{"error":"invalid key"}"""))
                : Json("""{"releases":[]}""")));
            var providers = new[] { ArtworkProviders.Find("discogs")!, ArtworkProviders.Find("fanarttv")! };
            var none = await ArtworkProviders.SearchAsync(client, providers, new ArtworkQuery("Album"), ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
            Assert.All(none.Outcomes, outcome => Assert.Equal(ProviderOutcomeKind.NeedsCredential, outcome.Kind));
            var wrong = await ArtworkProviders.SearchAsync(client, [providers[1]], new ArtworkQuery("Album"), ArtworkRequest.ForAlbum(MusicArt.Cover), _ => "secret-key-123");
            Assert.Equal(ProviderOutcomeKind.Rejected, Assert.Single(wrong.Outcomes).Kind);
            Assert.NotEmpty(log);
            Assert.DoesNotContain(log, line => line.Contains("secret-key-123", StringComparison.Ordinal) || line.Contains("http", StringComparison.OrdinalIgnoreCase));
        }
        finally { ArtworkProviders.Diagnostics = null; }
    }

    [Fact]
    public async Task ConnectionErrorsAreOfflineAndCancellingStopsTheSearch()
    {
        using var offline = new HttpClient(new Routes(_ => throw new HttpRequestException("No such host is known.")));
        var result = await ArtworkProviders.SearchAsync(offline, [ArtworkProviders.Find("deezer")!], new ArtworkQuery("Album"),
            ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal(ProviderOutcomeKind.Offline, Assert.Single(result.Outcomes).Kind);

        using var cancel = new CancellationTokenSource();
        using var slow = new HttpClient(new Routes(_ =>
        {
            cancel.Cancel();
            return Json("""{"data":[]}""");
        }));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => ArtworkProviders.SearchAsync(slow, [ArtworkProviders.Find("deezer")!],
            new ArtworkQuery("Album"), ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null, cancel.Token));
    }

    [Fact]
    public async Task TheAudioDbOffersFrontAndBackButNeverItsCdArtAndFanartNeverItsCdArt()
    {
        using var client = new HttpClient(new Routes(request => request.RequestUri!.Host switch
        {
            "www.theaudiodb.com" => Json("""
{"album":[{"idAlbum":"7","strAlbum":"Album","strArtist":"Band","intYearReleased":"1999",
                "strAlbumThumb":"https://r2.theaudiodb.com/a/front.jpg","strAlbumBack":"https://r2.theaudiodb.com/a/back.jpg","strAlbumCDart":"https://r2.theaudiodb.com/a/cd.png"},
                {"idAlbum":"8","strAlbum":"Another album","strArtist":"Band","strAlbumThumb":"https://r2.theaudiodb.com/b/front.jpg"}]}
"""),
            "musicbrainz.org" when request.RequestUri.AbsolutePath == "/ws/2/release-group/" => Json($$$"""{"release-groups":[{"id":"{{{Group}}}","score":100,"title":"Album","artist-credit":[{"name":"Band"}]}]}"""),
            "musicbrainz.org" => Json("""{"releases":[]}"""),
            "webservice.fanart.tv" => Json($$$$"""{"albums":{"{{{{Group}}}}":{"albumcover":[{"url":"https://assets.fanart.tv/fanart/music/x/albumcover/a.jpg"}],"cdart":[{"url":"https://assets.fanart.tv/fanart/music/x/cdart/c.png"}]}}}"""),
            _ => (HttpStatusCode.NotFound, new StringContent(""))
        }));
        var query = new ArtworkQuery("Album", Artist: "Band");
        var audioDb = ArtworkProviders.Find("theaudiodb")!;
        Assert.False(audioDb.Supports(ArtworkRequest.ForAlbum(MusicArt.Vinyl)));
        var front = await ArtworkProviders.SearchAsync(client, [audioDb], query, ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal("https://r2.theaudiodb.com/a/front.jpg", Assert.Single(front.Candidates).Image.AbsoluteUri);
        Assert.Equal("https://r2.theaudiodb.com/a/front.jpg/preview", front.Candidates[0].Thumbnail.AbsoluteUri);
        var back = await ArtworkProviders.SearchAsync(client, [audioDb], query, ArtworkRequest.ForAlbum(MusicArt.Back), _ => null);
        Assert.Equal("https://r2.theaudiodb.com/a/back.jpg", Assert.Single(back.Candidates).Image.AbsoluteUri);

        var fanart = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("fanarttv")!], query, ArtworkRequest.ForAlbum(MusicArt.Cover), _ => "key");
        var cover = Assert.Single(fanart.Candidates);
        Assert.Equal("https://assets.fanart.tv/preview/music/x/albumcover/a.jpg", cover.Thumbnail.AbsoluteUri);
        Assert.False(ArtworkProviders.Find("fanarttv")!.Supports(ArtworkRequest.ForAlbum(MusicArt.Vinyl)));
    }

    [Fact]
    public async Task DiscogsGivesFrontsWithTheirFormatAndItsOtherPhotosOnlyForReview()
    {
        using var client = new HttpClient(new Routes(request =>
        {
            var uri = request.RequestUri!;
            // The images' sizes are read from their headers: unknown here.
            if (uri.Host == "i.discogs.com")
                return (HttpStatusCode.NotFound, new StringContent(""));
            Assert.Equal("Discogs token=t", request.Headers.Authorization!.ToString());
            if (uri.AbsolutePath == "/database/search")
                return Json("""
{"results":[
                    {"id":1,"title":"Band - Album","format":["CD","Album"],"country":"Japan","year":"2001","cover_image":"https://i.discogs.com/cd.jpg","thumb":"https://i.discogs.com/cd-t.jpg","uri":"/release/1"},
                    {"id":2,"title":"Band - Album","format":["Vinyl","LP","Album","Reissue"],"country":"US","year":"2016","cover_image":"https://i.discogs.com/lp.jpg","thumb":"https://i.discogs.com/lp-t.jpg","uri":"/release/2"},
                    {"id":3,"title":"Band - Another Album","format":["Vinyl"],"cover_image":"https://i.discogs.com/other.jpg","uri":"/release/3"}]}
""");
            Assert.Equal("/releases/2", uri.AbsolutePath);
            return Json("""
{"formats":[{"name":"Vinyl","text":"Red Translucent"}],"images":[
                {"type":"primary","uri":"https://i.discogs.com/lp.jpg","uri150":"https://i.discogs.com/lp-150.jpg","width":600,"height":600},
                {"type":"secondary","uri":"https://i.discogs.com/label.jpg","uri150":"https://i.discogs.com/label-150.jpg","width":600,"height":600}]}
""");
        }));
        var discogs = ArtworkProviders.Find("discogs")!;
        var query = new ArtworkQuery("Album", Artist: "Band");
        var covers = await ArtworkProviders.SearchAsync(client, [discogs], query, ArtworkRequest.ForAlbum(MusicArt.Cover), _ => "t");
        Assert.Equal(["/lp.jpg", "/cd.jpg"], covers.Candidates.Select(item => item.Image.AbsolutePath));
        Assert.Equal((MusicFormat.Vinyl, "US", "2016", "LP, Album, Reissue"), (covers.Candidates[0].Format, covers.Candidates[0].Region, covers.Candidates[0].Year, covers.Candidates[0].Edition));
        Assert.All(covers.Candidates, item => Assert.False(item.Review));
        var records = await ArtworkProviders.SearchAsync(client, [discogs], query, ArtworkRequest.ForAlbum(MusicArt.Vinyl), _ => "t");
        var label = Assert.Single(records.Candidates);
        Assert.True(label.Review);
        Assert.Contains("Red Translucent", label.Edition);
        // What needs review is never chosen automatically.
        var automatic = await MusicArtworkAutomatic.FindAsync(client, [discogs], query, MusicArt.Vinyl, _ => "t");
        Assert.Null(automatic.Candidate);
        Assert.Equal(1, automatic.Reviewable);
    }

    private static byte[] Png(int width, int height)
    {
        var bytes = new byte[33];
        new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
        return bytes;
    }

    [Fact]
    public void ImageSizesAreReadFromTheirHeaders()
    {
        Assert.Equal((1200, 1180), MusicImageSize.Parse(Png(1200, 1180)));
        // JPEG: start, an APP0 segment, then the frame (height before width).
        byte[] jpeg = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x04, 0x00, 0x00, 0xFF, 0xC0, 0x00, 0x11, 0x08, 0x01, 0xF4, 0x02, 0x58, 0x03, 0, 0, 0, 0];
        Assert.Equal((600, 500), MusicImageSize.Parse(jpeg));
        Assert.Equal((300, 200), MusicImageSize.Parse([(byte)'G', (byte)'I', (byte)'F', (byte)'8', (byte)'9', (byte)'a', 0x2C, 0x01, 0xC8, 0x00]));
        Assert.Null(MusicImageSize.Parse([1, 2, 3]));
        Assert.True(MusicImageSize.TooSmall(499, 1000));
        Assert.False(MusicImageSize.TooSmall(500, 500));
        Assert.False(MusicImageSize.TooSmall(0, 0));
    }

    [Fact]
    public async Task LowQualityImagesAreDroppedByTheirRealSize()
    {
        var ranges = new List<string>();
        using var client = new HttpClient(new Routes(request =>
        {
            var uri = request.RequestUri!;
            if (uri.Host == "www.theaudiodb.com")
                return Json("""
{"album":[{"idAlbum":"7","strAlbum":"Album","strArtist":"Band","strAlbumThumb":"https://r2.theaudiodb.com/a/front.jpg","strAlbumBack":"https://r2.theaudiodb.com/a/back.jpg"}]}
""");
            ranges.Add(request.Headers.Range?.ToString() ?? "");
            return (HttpStatusCode.PartialContent, new ByteArrayContent(uri.AbsolutePath.EndsWith("front.jpg") ? Png(300, 300) : Png(1400, 1400)));
        }));
        var audioDb = ArtworkProviders.Find("theaudiodb")!;
        var query = new ArtworkQuery("Album", Artist: "Band");
        var front = await ArtworkProviders.SearchAsync(client, [audioDb], query, ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Empty(front.Candidates);
        Assert.Equal(ProviderOutcomeKind.LowQuality, Assert.Single(front.Outcomes).Kind);
        var back = await ArtworkProviders.SearchAsync(client, [audioDb], query, ArtworkRequest.ForAlbum(MusicArt.Back), _ => null);
        var kept = Assert.Single(back.Candidates);
        Assert.Equal((1400, 1400), (kept.Width, kept.Height));
        // Only the header is asked for.
        Assert.All(ranges, range => Assert.StartsWith("bytes=0-", range));
    }

    [Fact]
    public void FrontsOfferedOnTheBackTabGoLastAndAreNeverAutomatic()
    {
        ArtworkCandidate Item(string name, bool front = false, int size = 0) =>
            new("musicbrainz", name, new Uri($"https://x.test/{name}t"), new Uri($"https://x.test/{name}"), size, size, "", null)
            { Format = MusicFormat.Vinyl, Match = 100, OfferedFront = front };
        var ranked = MusicArtworkPriority.Rank([Item("front", front: true), Item("back")], MusicArtworkPriority.Default(MusicArt.Back));
        Assert.Equal(["back", "front"], ranked.Select(item => item.Title));
        Assert.True(MusicArtworkPriority.Automatic(ranked[0]));
        Assert.False(MusicArtworkPriority.Automatic(ranked[1]));
        Assert.False(MusicArtworkPriority.Automatic(Item("small", size: 300)));
    }

    [Fact]
    public void ManualChoicesAreKeptAndTheAutomaticChoiceCanBeRestored()
    {
        string data = Path.Combine(_temp.FullName, "data");
        Directory.CreateDirectory(data);
        string image = Path.Combine(_temp.FullName, "art.png");
        File.WriteAllBytes(image, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg=="));
        long album;
        string track = Path.Combine(_temp.FullName, "01.mp3");
        File.WriteAllBytes(track, [0]);
        string file = Path.Combine(data, "launcher.sqlite");
        {
            var database = new LauncherDatabase(file);
            album = database.Music.Import(new MusicAlbumProposal(_temp.FullName, "Album", "Band", "", "", MusicKind.Album, [new MusicTrackProposal(track, "One", "Band", 1, 1, 1000)], null, null, null, null), MusicKind.Album);
            Assert.True(database.Music.AutomaticMay(album, MusicArt.Cover));
            database.Music.SetArt(album, MusicArt.Cover, image, new MusicArtOrigin(false, "itunes", "https://is1-ssl.mzstatic.com/a.jpg", "Album"));
            Assert.True(database.Music.AutomaticMay(album, MusicArt.Cover));
            database.Music.SetArt(album, MusicArt.Back, image, new MusicArtOrigin(true, "discogs", "https://i.discogs.com/b.jpg", "Album"));
            database.Music.SetArt(album, MusicArt.Vinyl, image);
        }
        // After a restart: the user's choices stay theirs.
        var reopened = new LauncherDatabase(file);
        Assert.False(reopened.Music.AutomaticMay(album, MusicArt.Back));
        Assert.False(reopened.Music.AutomaticMay(album, MusicArt.Vinyl));
        Assert.Equal("discogs", reopened.Music.ArtOrigin(album, MusicArt.Back)!.Provider);
        Assert.Equal(new MusicArtOrigin(true, null, null, null), reopened.Music.ArtOrigin(album, MusicArt.Vinyl));
        reopened.Music.ReleaseArt(album, MusicArt.Back);
        Assert.True(reopened.Music.AutomaticMay(album, MusicArt.Back));
        Assert.NotNull(reopened.Music.Album(album)!.Back);
        reopened.Music.SetArt(album, MusicArt.Back, null);
        Assert.Null(reopened.Music.ArtOrigin(album, MusicArt.Back));
    }

    [Fact]
    public void EachPartHasItsOwnProviderOrderThatCanBeChanged()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "order.sqlite"));
        Assert.Equal(["discogs", "musicbrainz", "itunes", "fanarttv", "theaudiodb", "deezer", "bing"], database.Providers.MusicOrder(MusicArt.Cover).Select(item => item.Id));
        Assert.Equal(["discogs", "musicbrainz", "theaudiodb", "bing"], database.Providers.MusicOrder(MusicArt.Back).Select(item => item.Id));
        Assert.Equal(["discogs", "musicbrainz", "brave", "bing"], database.Providers.MusicOrder(MusicArt.Vinyl).Select(item => item.Id));
        database.Providers.SaveMusicOrder(MusicArt.Back, ["theaudiodb", "musicbrainz"]);
        Assert.Equal(["theaudiodb", "musicbrainz", "discogs", "bing"], database.Providers.MusicOrder(MusicArt.Back).Select(item => item.Id));
        // A provider that does not offer the part cannot be put in its order.
        Assert.Throws<ArgumentException>(() => database.Providers.SaveMusicOrder(MusicArt.Vinyl, ["itunes"]));
        // A provider switched off is left out.
        database.Providers.Save([("musicbrainz", false)]);
        Assert.DoesNotContain("musicbrainz", database.Providers.MusicOrder(MusicArt.Back).Select(item => item.Id));
    }

    private static (HttpStatusCode, HttpContent) Json(string text) => (HttpStatusCode.OK, new StringContent(text));

    private sealed class Routes(Func<HttpRequestMessage, (HttpStatusCode Status, HttpContent Content)> answer, TimeSpan? retryAfter = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (status, content) = answer(request);
            var response = new HttpResponseMessage(status) { RequestMessage = request, Content = content };
            if (retryAfter is { } wait && (int)status is 429 or 503)
                response.Headers.RetryAfter = new System.Net.Http.Headers.RetryConditionHeaderValue(wait);
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(response);
        }
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>
/// The album artwork providers against the real services (needs a connection; run with scripts/ProvidersLive.ps1
/// -Filter MusicArtworkLiveTests). They check real availability; the albums' real formats were checked on MusicBrainz.
/// </summary>
[Trait("Category", "Live")]
[Collection("ProviderHealth")]
public sealed class MusicArtworkLiveTests(ITestOutputHelper output)
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };

    private async Task<ArtworkSearchResult> Search(string provider, string title, string artist, MusicArt art, string? key = null)
    {
        var result = await ArtworkProviders.SearchAsync(Client, [ArtworkProviders.Find(provider)!], new ArtworkQuery(title, Artist: artist),
            ArtworkRequest.ForAlbum(art), _ => key);
        var outcome = Assert.Single(result.Outcomes);
        output.WriteLine($"{provider} · {title} · {art}: {outcome.Kind} ({outcome.Count}) "
            + string.Join(" | ", result.Candidates.Take(4).Select(item => $"{item.Format} {item.Year} {item.Region} {item.Edition} {(item.Review ? "review" : "")}")));
        return result;
    }

    private static async Task Downloads(ArtworkCandidate candidate)
    {
        var (bytes, extension) = await ArtworkProviders.DownloadAsync(Client, candidate, thumbnail: true);
        Assert.True(bytes.Length > 1000);
        Assert.Contains(extension, new[] { ".jpg", ".png", ".webp" });
    }

    [Fact]
    public async Task MusicBrainzPrefersAVinylFrontAndFindsARealRecordAndBack()
    {
        var covers = await Search("musicbrainz", "Random Access Memories", "Daft Punk", MusicArt.Cover);
        Assert.Equal(ProviderOutcomeKind.Found, covers.Outcomes[0].Kind);
        Assert.Equal(MusicFormat.Vinyl, covers.Candidates[0].Format);
        await Downloads(covers.Candidates[0]);
        var records = await Search("musicbrainz", "Abbey Road", "The Beatles", MusicArt.Vinyl);
        Assert.Equal(ProviderOutcomeKind.Found, records.Outcomes[0].Kind);
        Assert.All(records.Candidates, item => Assert.Equal(MusicFormat.Vinyl, item.Format));
        await Downloads(records.Candidates[0]);
        var backs = await Search("musicbrainz", "The Dark Side of the Moon", "Pink Floyd", MusicArt.Back);
        Assert.Equal(ProviderOutcomeKind.Found, backs.Outcomes[0].Kind);
    }

    [Fact]
    public async Task OpenProvidersFindRealCoversAndBacks()
    {
        var itunes = await Search("itunes", "Random Access Memories", "Daft Punk", MusicArt.Cover);
        Assert.Equal(ProviderOutcomeKind.Found, itunes.Outcomes[0].Kind);
        await Downloads(itunes.Candidates[0]);
        var deezer = await Search("deezer", "Random Access Memories", "Daft Punk", MusicArt.Cover);
        Assert.Equal(ProviderOutcomeKind.Found, deezer.Outcomes[0].Kind);
        await Downloads(deezer.Candidates[0]);
        var audioDb = await Search("theaudiodb", "Random Access Memories", "Daft Punk", MusicArt.Back);
        Assert.Equal(ProviderOutcomeKind.Found, audioDb.Outcomes[0].Kind);
        await Downloads(audioDb.Candidates[0]);
    }

    [Theory]
    [InlineData("Persona 3 Reload Original Soundtrack", "")]
    [InlineData("Persona 5 Original Soundtrack", "Shoji Meguro")]
    [InlineData("Silent Hill 2 Original Soundtrack", "Akira Yamaoka")]
    [InlineData("NieR:Automata Original Soundtrack", "")]
    [InlineData("The Legend of Zelda: Breath of the Wild Original Soundtrack", "")]
    public async Task SoundtracksAreFoundByAtLeastOneOpenProvider(string title, string artist)
    {
        int found = 0;
        foreach (string provider in new[] { "musicbrainz", "itunes", "deezer" })
        {
            var result = await Search(provider, title, artist, MusicArt.Cover);
            Assert.NotEqual(ProviderOutcomeKind.Failed, result.Outcomes[0].Kind);
            // Never another album: every certain result's title matches (titles in another script are left for review).
            Assert.All(result.Candidates.Where(item => !item.Review), item => Assert.True(MusicMatch.Title(title, item.Album) > 0, item.Album));
            found += result.Candidates.Count;
        }
        Assert.True(found > 0);
    }

    [Fact]
    public async Task AnAlbumThatDoesNotExistIsNotFound()
    {
        foreach (string provider in new[] { "musicbrainz", "itunes", "deezer" })
            Assert.Equal(ProviderOutcomeKind.AlbumNotFound, (await Search(provider, "Qzxv Nonexistent Album 48213", "Nobody Qzxv", MusicArt.Cover)).Outcomes[0].Kind);
    }

    [Theory]
    [InlineData("discogs")]
    [InlineData("fanarttv")]
    public async Task WrongKeysAreRefused(string provider) =>
        Assert.Equal(ProviderOutcomeKind.Rejected, (await Search(provider, "Abbey Road", "The Beatles", MusicArt.Cover, "wrong-key-0000")).Outcomes[0].Kind);
}

[CollectionDefinition("ProviderHealth", DisableParallelization = true)]
public sealed class ProviderHealthCollection;
