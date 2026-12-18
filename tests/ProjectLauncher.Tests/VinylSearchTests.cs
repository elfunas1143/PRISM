using System.Collections.Concurrent;
using System.Net;
using System.Numerics;
using ProjectLauncher.Core;
using Xunit;
using static ProjectLauncher.Tests.SyntheticDiscs;

namespace ProjectLauncher.Tests;

/// <summary>
/// The record search against simulated providers: editions, mixed and missing vinyl editions, Japanese titles,
/// soundtracks, missing keys, failing providers, duplicates, cancellation and the user's own choice. Every answer and photo is made here; nothing goes to the network.
/// </summary>
[Collection("ProviderHealth")]
public sealed class VinylSearchTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-vinyl-search-");
    private readonly RateGate _discogsGate = DiscogsVinyl.Gate;

    public VinylSearchTests()
    {
        DiscogsVinyl.Gate = new RateGate(TimeSpan.Zero);
        Reset();
    }

    public void Dispose()
    {
        DiscogsVinyl.Gate = _discogsGate;
        Reset();
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    private static void Reset()
    {
        AnalysisCache.Reset();
        ProviderHealth.Reset();
    }

    // ---- Photos ----

    private static readonly Vector3 White = new(0.96f, 0.96f, 0.95f);

    /// <summary>Record photos that differ in layout, so none is a near-copy of another.</summary>
    private static byte[] Photo(int variant)
    {
        RgbaImage image;
        switch (variant)
        {
            case 0:
                image = Canvas(1000, 1000, White);
                Vinyl(image, new DiscEllipse(500, 500, 470, 470, 0));
                break;
            case 1:
                image = Canvas(1000, 800, new Vector3(0.35f, 0.45f, 0.6f));
                Vinyl(image, new DiscEllipse(380, 400, 330, 330, 0), Surface.Solid, new Vector3(0.75f, 0.1f, 0.12f));
                break;
            case 2:
                image = Canvas(900, 900, new Vector3(0.15f, 0.15f, 0.16f));
                Vinyl(image, new DiscEllipse(560, 430, 300, 300, 0), Surface.Marbled, new Vector3(0.2f, 0.3f, 0.7f));
                break;
            default:
                image = Canvas(1000, 700, new Vector3(0.55f, 0.38f, 0.22f), texture: true);
                Vinyl(image, new DiscEllipse(330, 350, 300, 300, 0));
                break;
        }
        Noise(image);
        return PngCodec.Encode(image);
    }

    [Fact]
    public void EachTestPhotoShowsOneRecord()
    {
        foreach (int variant in Enumerable.Range(0, 4))
        {
            var analysis = DiscDetector.Analyse(PngCodec.Decode(Photo(variant)), new DiscHints(MusicFormat.Vinyl, "Vinyl", 100));
            Assert.True(analysis.Extracted.Count == 1, $"Photo {variant}: " + string.Join(" | ", analysis.Discs.Select(disc =>
                $"{disc.Kind} {disc.Ellipse} p={disc.VinylProbability:0.00} cov={disc.Coverage:0.00} label={disc.LabelRatio:0.00}")));
            Assert.Equal(DiscKind.Vinyl, analysis.Extracted[0].Disc.Kind);
        }
        var looks = Enumerable.Range(0, 4).Select(variant => ImageFingerprint.Perceptual(PngCodec.Decode(Photo(variant)))).ToArray();
        foreach (int a in Enumerable.Range(0, 4))
            foreach (int b in Enumerable.Range(a + 1, 3 - a))
                Assert.False(ImageFingerprint.Similar(looks[a], looks[b]), $"Photos {a} and {b} look alike.");
    }

    private static byte[] CdPhoto()
    {
        var image = Canvas(900, 900, White);
        OpticalDisc(image, new DiscEllipse(450, 450, 400, 400, 0));
        Noise(image);
        return PngCodec.Encode(image);
    }

    // ---- Simulated services ----

    private sealed class Web(Func<HttpRequestMessage, (HttpStatusCode Status, string Body)> answer) : HttpMessageHandler
    {
        public ConcurrentQueue<string> Requests { get; } = new();
        public ConcurrentQueue<HttpRequestMessage> Messages { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Enqueue(request.RequestUri!.AbsoluteUri);
            Messages.Enqueue(request);
            var (status, body) = answer(request);
            var response = new HttpResponseMessage(status) { RequestMessage = request, Content = new StringContent(body) };
            if (request.RequestUri.AbsolutePath.EndsWith(".html", StringComparison.Ordinal) || body.StartsWith("<", StringComparison.Ordinal))
                response.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/html");
            return Task.FromResult(response);
        }

        public int Count(string part) => Requests.Count(url => url.Contains(part, StringComparison.Ordinal));
    }

    private sealed class Photos
    {
        public ConcurrentDictionary<string, byte[]> Images { get; } = new(StringComparer.Ordinal);
        public ConcurrentQueue<string> Downloaded { get; } = new();

        public Task<(byte[] Bytes, string Extension)> Download(VinylImageRef image, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            string url = image.Image.Image.AbsoluteUri;
            Downloaded.Enqueue(url);
            return Images.TryGetValue(url, out var bytes) ? Task.FromResult((bytes, ".png")) : throw new HttpRequestException("Not found.", null, HttpStatusCode.NotFound);
        }
    }

    private static VinylSearchServices Services(Web web, Photos photos, Func<string, string?>? keys = null) =>
        new(new HttpClient(web), new HttpClient(web), keys ?? (_ => null), (bytes, _) => PngCodec.Decode(bytes))
        {
            Download = photos.Download
        };

    private static VinylSearchSettings Only(params string[] sources) => new()
    {
        Escalate = false,
        Enough = 50,
        Sources = VinylSources.All.Select(source => new VinylSourceSetting(source.Id, sources.Contains(source.Id))).ToArray()
    };

    private static readonly VinylAlbum Discovery = new("Discovery", "Daft Punk", "2001");
    private static readonly VinylAlbum Persona = new("Persona 5 Original Soundtrack", "Shoji Meguro", Soundtrack: true);

    // Discogs: a master with vinyl versions (and a CD version, never opened); each release has a main and a second image.
    private static (HttpStatusCode, string) Discogs(string url, int versions)
    {
        if (url.Contains("type=master", StringComparison.Ordinal))
            return (HttpStatusCode.OK, versions == 0 ? """{"results":[]}""" : """{"results":[{"id":77,"title":"Daft Punk - Discovery","uri":"/master/77"}]}""");
        if (url.Contains("/masters/77/versions", StringComparison.Ordinal))
        {
            var items = Enumerable.Range(0, versions).Select(index =>
                $$"""{"id":{{1000 + index}},"title":"Discovery","format":"2xLP, Album","major_formats":["Vinyl"],"released":"{{2001 + index}}","country":"France","label":"Virgin","catno":"V2940-{{index}}","uri":"/release/{{1000 + index}}"}""")
                .Append("""{"id":5,"title":"Discovery","format":"CD, Album","major_formats":["CD"],"released":"2001","country":"Europe","label":"Virgin","catno":"CD-1"}""");
            return (HttpStatusCode.OK, $$"""{"versions":[{{string.Join(",", items)}}]}""");
        }
        if (url.Contains("type=release", StringComparison.Ordinal))
            return (HttpStatusCode.OK, """{"results":[]}""");
        if (System.Text.RegularExpressions.Regex.Match(url, @"/releases/(\d+)") is { Success: true } release)
        {
            string id = release.Groups[1].Value;
            return (HttpStatusCode.OK, $$"""
                {"id":{{id}},"title":"Discovery","year":2001,"country":"France","uri":"https://www.discogs.com/release/{{id}}",
                 "formats":[{"name":"Vinyl","qty":"2","descriptions":["LP","Album"],"text":"Red Translucent"}],
                 "labels":[{"name":"Virgin","catno":"V2940-{{id}}"}],
                 "identifiers":[{"type":"Barcode","value":"7 24384 96061 5"}],
                 "images":[{"type":"primary","uri":"https://i.discogs.com/{{id}}/front.jpg","uri150":"https://i.discogs.com/{{id}}/front-150.jpg","width":1000,"height":1000},
                           {"type":"secondary","uri":"https://i.discogs.com/{{id}}/record.jpg","uri150":"https://i.discogs.com/{{id}}/record-150.jpg","width":1000,"height":1000}]}
                """);
        }
        return (HttpStatusCode.NotFound, "{}");
    }

    private const string Group = "11111111-1111-1111-1111-111111111111";
    private const string CdOnly = "22222222-2222-2222-2222-222222222222";
    private const string Mixed = "33333333-3333-3333-3333-333333333333";
    private const string VinylOnly = "44444444-4444-4444-4444-444444444444";

    // MusicBrainz: one album with a CD edition, a box with a vinyl and a CD, and a vinyl edition.
    private static (HttpStatusCode, string)? MusicBrainz(string url, bool vinyl = true, Func<string, string>? archive = null)
    {
        if (url.Contains("musicbrainz.org/ws/2/release-group/", StringComparison.Ordinal))
            return (HttpStatusCode.OK, $$"""{"release-groups":[{"id":"{{Group}}","title":"Discovery","score":100,"artist-credit":[{"name":"Daft Punk"}]}]}""");
        if (url.Contains("musicbrainz.org/ws/2/release?release-group=", StringComparison.Ordinal))
        {
            string Release(string id, string formats, string country) =>
                $$"""{"id":"{{id}}","title":"Discovery","country":"{{country}}","date":"2001-03-12","media":[{{formats}}],"cover-art-archive":{"artwork":true,"count":2,"front":true,"back":false,"darkened":false} }""";
            var releases = new List<string> { Release(CdOnly, """{"format":"CD"}""", "XE") };
            if (vinyl)
            {
                releases.Add(Release(Mixed, """{"format":"12\" Vinyl"},{"format":"CD"}""", "JP"));
                releases.Add(Release(VinylOnly, """{"format":"12\" Vinyl"},{"format":"12\" Vinyl"}""", "FR"));
            }
            return (HttpStatusCode.OK, $$"""{"releases":[{{string.Join(",", releases)}}]}""");
        }
        if (url.Contains("musicbrainz.org/ws/2/release/", StringComparison.Ordinal))
            return (HttpStatusCode.OK, """
                {"barcode":"724384960615","label-info":[{"catalog-number":"V2940","label":{"name":"Virgin"}}],
                 "relations":[{"type":"official homepage","url":{"resource":"https://www.daftpunk.com/"}},{"type":"social network","url":{"resource":"https://www.facebook.com/daftpunk"}}],
                 "artist-credit":[]}
                """);
        if (url.Contains("coverartarchive.org/release/", StringComparison.Ordinal))
        {
            string id = url[(url.LastIndexOf('/') + 1)..];
            return (HttpStatusCode.OK, archive?.Invoke(id) ?? Archive(id, ("Medium", "1")));
        }
        return null;
    }

    private static string Archive(string release, params (string Type, string Name)[] images) =>
        $$"""{"images":[{{string.Join(",", images.Select(image =>
            $$"""{"types":["{{image.Type}}"],"front":false,"back":false,"comment":"","image":"https://coverartarchive.org/release/{{release}}/{{image.Name}}.jpg","thumbnails":{"500":"https://coverartarchive.org/release/{{release}}/{{image.Name}}-500.jpg","1200":"https://coverartarchive.org/release/{{release}}/{{image.Name}}-1200.jpg"} }"""))}}]}""";

    private static string Caa(string release, string name) => $"https://coverartarchive.org/release/{release}/{name}.jpg";

    // ---- 16. Several physical editions ----

    [Fact]
    public async Task DiscogsOpensFiveThenTenThenTwentyVinylEditionsAndKeepsEachImagesEdition()
    {
        foreach (var (level, expected) in new[] { (VinylSearchLevel.Quick, 5), (VinylSearchLevel.Extended, 10), (VinylSearchLevel.Deep, 20) })
        {
            Reset();
            var web = new Web(request => Discogs(request.RequestUri!.AbsoluteUri, 25));
            var photos = new Photos();
            // Every image is the same photo: the first one is analysed, the others are duplicates.
            foreach (int id in Enumerable.Range(1000, 25))
            {
                photos.Images[$"https://i.discogs.com/{id}/front.jpg"] = Photo(0);
                photos.Images[$"https://i.discogs.com/{id}/record.jpg"] = Photo(0);
            }
            var search = new VinylArtworkSearch(Services(web, photos, id => id == "discogs" ? "token" : null), Only("discogs"));
            var report = await search.RunAsync(Discovery, level, CancellationToken.None);

            Assert.Equal(expected, web.Count("api.discogs.com/releases/"));
            Assert.Equal(0, web.Count("/releases/5"));
            // Main and secondary images of every edition are looked at, each only once.
            Assert.Equal(expected * 2, report.Images);
            Assert.Equal(expected * 2 - 1, report.Duplicates);
            var found = Assert.Single(search.Candidates);
            Assert.Contains("Virgin", found.Origin.Edition);
            Assert.Contains("Red Translucent", found.Origin.Edition);
            Assert.Contains("Red Translucent", found.Origin.Hints.Description);
            Assert.Equal(MusicFormat.Vinyl, found.Origin.Hints.EditionFormat);
            Assert.True(found.Valid);
            // The token goes only in the header, never in an address.
            Assert.All(web.Requests, url => Assert.DoesNotContain("token", url));
            Assert.All(web.Messages, message => Assert.Equal("Discogs", message.Headers.Authorization?.Scheme));
        }
    }

    // ---- 17. Mixed CD and vinyl editions ----

    [Fact]
    public async Task MixedEditionsAreLookedAtButTheirCdIsNeverARecord()
    {
        var web = new Web(request => MusicBrainz(request.RequestUri!.AbsoluteUri, archive: id => id switch
        {
            Mixed => Archive(Mixed, ("Medium", "cd"), ("Other", "record")),
            VinylOnly => Archive(VinylOnly, ("Medium", "record"), ("Front", "front")),
            _ => Archive(id, ("Front", "front"))
        }) ?? (HttpStatusCode.NotFound, "{}"));
        var photos = new Photos();
        photos.Images[Caa(Mixed, "cd")] = CdPhoto();
        photos.Images[Caa(Mixed, "record")] = Photo(1);
        photos.Images[Caa(VinylOnly, "record")] = Photo(0);
        photos.Images[Caa(VinylOnly, "front")] = Photo(2);
        var search = new VinylArtworkSearch(Services(web, photos), Only("musicbrainz"));
        var report = await search.RunAsync(Discovery, VinylSearchLevel.Quick, CancellationToken.None);

        // The CD-only edition is never asked for; the vinyl-only one comes before the box.
        Assert.Equal(0, web.Count("coverartarchive.org/release/" + CdOnly));
        var archive = web.Requests.Where(url => url.Contains("coverartarchive.org", StringComparison.Ordinal)).ToArray();
        Assert.Equal(2, archive.Length);
        Assert.Contains(VinylOnly, archive[0]);
        // Images that are not «Medium» are looked at too.
        Assert.Contains(photos.Downloaded, url => url == Caa(Mixed, "record"));
        Assert.Contains(photos.Downloaded, url => url == Caa(VinylOnly, "front"));
        // The box's CD is found and rejected; its record and the vinyl edition's are records.
        var cd = search.Candidates.Where(item => item.Origin.Image.Image.AbsoluteUri == Caa(Mixed, "cd")).ToArray();
        Assert.All(cd, item => Assert.False(item.Valid));
        Assert.Contains(search.Candidates, item => item.Origin.Image.Image.AbsoluteUri == Caa(Mixed, "record") && item.Valid && item.Disc.Kind == DiscKind.Vinyl);
        Assert.Contains(search.Candidates, item => item.Origin.Image.Image.AbsoluteUri == Caa(VinylOnly, "record") && item.Valid);
        Assert.True(report.Rejected >= 1);
        // The archive's originals may be kept; the edition says where it came from.
        Assert.All(search.Candidates, item => Assert.True(item.Origin.KeepOriginal));
        Assert.Contains(search.Candidates, item => item.Origin.Edition.Contains("JP", StringComparison.Ordinal));
    }

    // ---- 18. No vinyl edition ----

    [Fact]
    public async Task AnAlbumWithoutVinylFindsNothingAndFailsNothing()
    {
        var web = new Web(request =>
        {
            string url = request.RequestUri!.AbsoluteUri;
            return url.Contains("discogs", StringComparison.Ordinal) ? Discogs(url, 0) : MusicBrainz(url, vinyl: false) ?? (HttpStatusCode.NotFound, "{}");
        });
        var photos = new Photos();
        var search = new VinylArtworkSearch(Services(web, photos, id => id == "discogs" ? "token" : null), Only("discogs", "musicbrainz"));
        var report = await search.RunAsync(Discovery, VinylSearchLevel.Quick, CancellationToken.None);

        Assert.Equal(0, web.Count("coverartarchive.org"));
        Assert.Equal(0, web.Count("api.discogs.com/releases/"));
        Assert.Empty(photos.Downloaded);
        Assert.Empty(search.Candidates);
        Assert.Empty(report.Errors);
        Assert.Equal(0, report.Usable);
    }

    // ---- 19. Japanese title ----

    [Fact]
    public void JapaneseTitlesAreRecognised()
    {
        var japanese = new VinylAlbum("ペルソナ5 オリジナル・サウンドトラック", Soundtrack: true);
        Assert.Equal(100, VinylQueries.Relevance(japanese, "ペルソナ5 オリジナル・サウンドトラック アナログ盤"));
        Assert.Equal(0, VinylQueries.Relevance(japanese, "ペルソナ3 オリジナル・サウンドトラック"));
    }

    // ---- 20. Game soundtrack ----

    [Fact]
    public void SoundtracksAreRecognisedByTheirGame()
    {
        Assert.Equal("Persona 5", Persona.Game);
        Assert.Equal("NieR:Automata", new VinylAlbum("NieR:Automata Original Soundtrack", Soundtrack: true).Game);
        Assert.Equal("Hollow Knight", new VinylAlbum("Hollow Knight (Original Soundtrack)", Soundtrack: true).Game);
        // Another number is another game.
        Assert.Equal(0, VinylQueries.Relevance(Persona, "Persona 3 Reload Vinyl Soundtrack"));
        Assert.Equal(100, VinylQueries.Relevance(Persona, "Persona 5 Vinyl Soundtrack 4xLP Box Set"));
        Assert.Equal(0, VinylQueries.Relevance(Discovery, "Homework vinyl"));
    }

    // ---- 21. Providers without credentials ----

    [Fact]
    public async Task WithoutKeysDiscogsIsSkippedAndMusicBrainzStillSearches()
    {
        var web = new Web(request => MusicBrainz(request.RequestUri!.AbsoluteUri) ?? (HttpStatusCode.NotFound, "{}"));
        var photos = new Photos();
        photos.Images[Caa(VinylOnly, "1")] = Photo(0);
        photos.Images[Caa(Mixed, "1")] = Photo(1);
        var settings = new VinylSearchSettings { Escalate = false };
        var search = new VinylArtworkSearch(Services(web, photos), settings);
        var report = await search.RunAsync(Persona with { Title = "Discovery", Artist = "Daft Punk", Soundtrack = false }, VinylSearchLevel.Quick, CancellationToken.None);

        Assert.Equal(0, web.Count("discogs.com"));
        Assert.Equal(0, web.Count("bing.com"));
        Assert.Equal("needs-credential", report.Errors["discogs"]);
        Assert.Equal(2, search.Candidates.Count(item => item.Valid));
    }

    // ---- 22. A provider temporarily unavailable ----

    [Fact]
    public async Task AFailingProviderNeverStopsTheOthers()
    {
        var web = new Web(request =>
        {
            string url = request.RequestUri!.AbsoluteUri;
            return url.Contains("discogs", StringComparison.Ordinal) ? (HttpStatusCode.ServiceUnavailable, "") : MusicBrainz(url) ?? (HttpStatusCode.NotFound, "{}");
        });
        var photos = new Photos();
        photos.Images[Caa(VinylOnly, "1")] = Photo(0);
        photos.Images[Caa(Mixed, "1")] = Photo(3);
        var messages = new ConcurrentQueue<string>();
        var search = new VinylArtworkSearch(Services(web, photos, id => id == "discogs" ? "secret-token" : null), Only("discogs", "musicbrainz"))
        {
            Diagnostics = messages.Enqueue
        };
        var report = await search.RunAsync(Discovery, VinylSearchLevel.Quick, CancellationToken.None);

        Assert.True(web.Count("api.discogs.com") >= 2);
        Assert.Equal("HTTP 503", report.Errors["discogs"]);
        Assert.Equal(2, search.Candidates.Count);
        // The log says which source failed and never contains the key.
        Assert.Contains(messages, line => line.Contains("discogs", StringComparison.Ordinal));
        Assert.All(messages, line => Assert.DoesNotContain("secret-token", line));
    }

    [Fact]
    public async Task AnImageThatIsNotAnImageIsSkipped()
    {
        var web = new Web(request => MusicBrainz(request.RequestUri!.AbsoluteUri, archive: id => Archive(id, ("Medium", "broken"), ("Other", "good")))
            ?? (HttpStatusCode.NotFound, "{}"));
        var photos = new Photos();
        photos.Images[Caa(VinylOnly, "broken")] = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        photos.Images[Caa(VinylOnly, "good")] = Photo(0);
        var search = new VinylArtworkSearch(Services(web, photos), Only("musicbrainz"));
        await search.RunAsync(Discovery, VinylSearchLevel.Quick, CancellationToken.None);
        var found = Assert.Single(search.Candidates, item => item.Origin.Image.Image.AbsoluteUri.StartsWith("https://coverartarchive.org/release/" + VinylOnly, StringComparison.Ordinal));
        Assert.Equal(Caa(VinylOnly, "good"), found.Origin.Image.Image.AbsoluteUri);
    }

    // ---- 24. Duplicate images ----

    [Fact]
    public async Task TheSamePhotoIsAnalysedOnceEvenFromAnotherAddressOrSlightlyChanged()
    {
        var web = new Web(request => MusicBrainz(request.RequestUri!.AbsoluteUri, archive: id => Archive(id, ("Medium", "a"), ("Other", "b"), ("Other", "c")))
            ?? (HttpStatusCode.NotFound, "{}"));
        var photos = new Photos();
        byte[] photo = Photo(0);
        photos.Images[Caa(VinylOnly, "a")] = photo;
        photos.Images[Caa(VinylOnly, "b")] = photo;
        // The same photo with one pixel changed (another encoding of it): a different file, the same picture.
        var changed = PngCodec.Decode(photo);
        changed.Set(10, 10, 0, 0, 0);
        photos.Images[Caa(VinylOnly, "c")] = PngCodec.Encode(changed);
        photos.Images[Caa(Mixed, "a")] = Photo(2);
        var search = new VinylArtworkSearch(Services(web, photos), Only("musicbrainz"));
        var report = await search.RunAsync(Discovery, VinylSearchLevel.Quick, CancellationToken.None);
        Assert.Equal(2, report.Duplicates);
        Assert.Single(search.Candidates, item => item.Origin.Image.Image.AbsoluteUri.Contains(VinylOnly, StringComparison.Ordinal));
        // An image address found twice is not even downloaded twice.
        Assert.Equal(photos.Downloaded.Count, photos.Downloaded.Distinct().Count());
    }

    // ---- 25. Cancellation ----

    [Fact]
    public async Task CancellingDuringTheProcessingEndsTheSearchCleanly()
    {
        var web = new Web(request => Discogs(request.RequestUri!.AbsoluteUri, 8));
        using var cancellation = new CancellationTokenSource();
        int downloads = 0;
        var services = Services(web, new Photos(), id => id == "discogs" ? "token" : null) with
        {
            Download = async (image, token) =>
            {
                if (Interlocked.Increment(ref downloads) == 1)
                    await cancellation.CancelAsync();
                await Task.Delay(Timeout.Infinite, token);
                return (Array.Empty<byte>(), ".png");
            }
        };
        var started = DateTimeOffset.UtcNow;
        var report = await new VinylArtworkSearch(services, Only("discogs")).RunAsync(Discovery, VinylSearchLevel.Deep, cancellation.Token);
        Assert.True(report.Cancelled);
        Assert.Equal(0, report.Discs);
        Assert.True(DateTimeOffset.UtcNow - started < TimeSpan.FromSeconds(10));
        // No more editions were opened after the cancellation.
        Assert.True(web.Count("api.discogs.com/releases/") <= 5);
    }

    [Fact]
    public void TheDetectionStopsWhenCancelled()
    {
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.ThrowsAny<OperationCanceledException>(() => DiscDetector.Analyse(PngCodec.Decode(Photo(0)), null, cancelled.Token));
    }

    // ---- 26. The user's own choice ----

    private static VinylCandidate Candidate(byte[] photo, bool keep, int match = 100, string source = "musicbrainz")
    {
        var hints = new DiscHints(MusicFormat.Vinyl, "Vinyl, LP", match);
        var analysis = DiscDetector.Analyse(PngCodec.Decode(photo), hints);
        var extracted = analysis.Extracted.First();
        var image = new VinylImageRef(source, source, new ArtworkCandidate(source, "Discovery", new Uri("https://coverartarchive.org/t.jpg"),
            new Uri("https://coverartarchive.org/full.jpg"), analysis.Width, analysis.Height, "rights", new Uri("https://musicbrainz.org/release/x")), hints, Web: !keep)
        { KeepOriginal = keep, Edition = "2001 · FR" };
        return new VinylCandidate("key", image, extracted, DiscEvaluator.Evaluate(extracted.Disc, match, true), analysis.Discs.Count, analysis.Width, analysis.Height)
        {
            OriginalBytes = photo, OriginalExtension = ".png", OriginalHash = ImageFingerprint.Exact(photo)
        };
    }

    [Fact]
    public void TheUsersChoiceIsKeptAndOnlyHighConfidenceRecordsAreAppliedAlone()
    {
        string data = Path.Combine(_temp.FullName, "data");
        Directory.CreateDirectory(data);
        string track = Path.Combine(_temp.FullName, "01.mp3");
        File.WriteAllBytes(track, [0]);
        var database = new LauncherDatabase(Path.Combine(data, "launcher.sqlite"));
        long album = database.Music.Import(new MusicAlbumProposal(_temp.FullName, "Discovery", "Daft Punk", "", "", MusicKind.Album,
            [new MusicTrackProposal(track, "One More Time", "Daft Punk", 1, 1, 1000)], null, null, null, null), MusicKind.Album);

        var high = Candidate(Photo(0), keep: true);
        Assert.Equal(DiscConfidence.High, high.Evaluation.Confidence);
        var medium = Candidate(Photo(2), keep: false, match: 70, source: "bing");
        Assert.NotEqual(DiscConfidence.High, medium.Evaluation.Confidence);
        Assert.Same(high, VinylArtworkSearch.Automatic([medium, high]));
        Assert.Null(VinylArtworkSearch.Automatic([medium]));

        // The user chooses the medium one: it is theirs, and the automatic search may not replace it.
        string texture = Path.Combine(_temp.FullName, "record.png");
        File.WriteAllBytes(texture, medium.ProcessedPng);
        database.Music.SetArt(album, MusicArt.Vinyl, texture, new MusicArtOrigin(true, "bing", medium.Origin.Image.Image.AbsoluteUri, "Discovery"));
        var record = VinylArchive.Save(data, album, medium, manual: true, new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero));
        var reopened = new LauncherDatabase(Path.Combine(data, "launcher.sqlite"));
        Assert.False(reopened.Music.AutomaticMay(album, MusicArt.Vinyl));
        Assert.True(reopened.Music.ArtOrigin(album, MusicArt.Vinyl)!.Manual);
        var loaded = VinylArchive.Load(data, album)!;
        Assert.True(loaded.Manual);
        Assert.Equal(record.OriginalHash, loaded.OriginalHash);
        // A web photo is never kept on disk (only transient storage is allowed); its description is.
        Assert.Null(loaded.OriginalFile);
        Assert.Equal(["record.json"], Directory.GetFiles(VinylArchive.Folder(data, album)).Select(Path.GetFileName));
        Assert.Equal(medium.Resolution, loaded.ProcessedSide);
        Assert.NotEmpty(loaded.Reasons);

        // An archive photo keeps its original next to the description; the previous one goes.
        var kept = VinylArchive.Save(data, album, high, manual: false);
        Assert.Equal("original.png", kept.OriginalFile);
        Assert.Equal(high.OriginalBytes, File.ReadAllBytes(Path.Combine(VinylArchive.Folder(data, album), "original.png")));
        Assert.Equal(2, Directory.GetFiles(VinylArchive.Folder(data, album)).Length);
        Assert.Equal("2001 · FR", VinylArchive.Load(data, album)!.Edition);
    }

    // ---- Settings, web safety and page reading ----

    [Fact]
    public void SettingsKeepTheOrderAndBingStartsOff()
    {
        var defaults = new VinylSearchSettings().Normalised();
        Assert.Equal(["discogs", "musicbrainz", "bing"], defaults.Sources.Select(item => item.Id));
        Assert.False(defaults.Sources.Single(item => item.Id == "bing").Enabled);
        Assert.All(defaults.Sources.Where(item => item.Id != "bing"), item => Assert.True(item.Enabled));
        Assert.Equal(VinylSearchLevel.Quick, defaults.Level);

        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "settings.sqlite"));
        Assert.Equal(defaults.Sources, database.VinylSearch.Settings().Sources);
        // An old order without a source gets it in its default place; sources that no longer exist (the shops and
        // Brave of an earlier version) go.
        database.VinylSearch.Save(defaults with
        {
            Level = VinylSearchLevel.Extended,
            Sources = [new("brave", true), new("musicbrainz", true), new("iam8bit", true), new("discogs", false)]
        });
        var stored = database.VinylSearch.Settings();
        Assert.Equal(VinylSearchLevel.Extended, stored.Level);
        Assert.Equal(["musicbrainz", "discogs", "bing"], stored.Sources.Select(item => item.Id));
        Assert.False(stored.Sources.Single(item => item.Id == "discogs").Enabled);
    }

    [Fact]
    public void LinksFromTheWebNeverReachThisComputerOrTheLocalNetwork()
    {
        Assert.True(PublicWeb.Allowed(new Uri("https://cdn.shopify.com/a.png")));
        foreach (string link in new[] { "http://cdn.shopify.com/a.png", "https://127.0.0.1/a.png", "https://localhost/a.png", "https://router.lan/a.png",
            "https://cdn.shopify.com:8443/a.png", "https://user:pass@cdn.shopify.com/a.png", "https://[::1]/a.png", "https://printer.local/a.png", "file:///C:/a.png" })
            Assert.False(PublicWeb.Allowed(new Uri(link)), link);
        foreach (string address in new[] { "127.0.0.1", "10.1.2.3", "172.16.0.1", "192.168.1.1", "169.254.1.1", "100.64.0.1", "0.0.0.0", "::1", "fe80::1", "fd00::1", "::ffff:192.168.1.1" })
            Assert.False(PublicWeb.IsPublic(IPAddress.Parse(address)), address);
        Assert.True(PublicWeb.IsPublic(IPAddress.Parse("151.101.1.1")));
        Assert.True(PublicWeb.IsPublic(IPAddress.Parse("2606:4700::1")));

        Assert.Equal("png", PublicWeb.Validate(Photo(0)).TrimStart('.'));
        Assert.Throws<InvalidDataException>(() => PublicWeb.Validate("<html>not an image</html>"u8.ToArray()));
    }
}
