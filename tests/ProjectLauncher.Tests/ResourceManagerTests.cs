using System.Net;
using System.Security.Cryptography;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

/// <summary>R7: the resource manager's data, tabs, providers, credentials and display platforms.</summary>
public sealed class ResourceManagerTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-resources-r7-");
    private static readonly ProfileSettings Settings = new(LauncherLanguage.Spanish, LauncherInterface.Shelf, LauncherInterface.Shelf);

    [Fact]
    public void EachDiscKeepsItsOwnLabelAndFallsBackToTheFirst()
    {
        var (database, _, games) = Library();
        long game = games["Alpha"];
        var resources = database.Resources;
        // A label stored before R7 is the label of disc 1 (slot 0): it stays where it was.
        resources.Import(game, ResourceKind.Disc, Image("disc1.png", 1));
        Assert.Equal(resources.FindPresentationSource(game, ResourceKind.Disc, 0), resources.FindPresentationSource(game, ResourceKind.Disc, 2));

        resources.ImportAt(game, ResourceKind.Disc, 1, Image("disc2.png", 2));
        var first = resources.FindPresentationSource(game, ResourceKind.Disc, 0)!;
        var second = resources.FindPresentationSource(game, ResourceKind.Disc, 1)!;
        Assert.NotEqual(first.Hash, second.Hash);
        // A disc without its own label shows disc 1's.
        Assert.Equal(first.Hash, resources.FindPresentationSource(game, ResourceKind.Disc, 3)!.Hash);

        // Replacing disc 2 keeps disc 1; giving disc 3 disc 1's image is the fallback, not a copy.
        resources.ImportAt(game, ResourceKind.Disc, 1, Image("disc2b.png", 3));
        Assert.NotEqual(second.Hash, resources.FindPresentationSource(game, ResourceKind.Disc, 1)!.Hash);
        resources.ImportAt(game, ResourceKind.Disc, 2, Image("disc1-again.png", 1));
        Assert.Equal([0, 1], resources.List(game).Where(item => item.Kind == ResourceKind.Disc).Select(item => item.Slot).ToArray());
        Assert.Equal(first.Hash, resources.FindPresentationSource(game, ResourceKind.Disc, 2)!.Hash);

        // Only discs have more than one slot; the other kinds replace their single resource.
        Assert.Throws<ArgumentOutOfRangeException>(() => resources.ImportAt(game, ResourceKind.FrontCover, 1, Image("cover.png", 4)));
        Assert.Throws<ArgumentOutOfRangeException>(() => resources.ImportAt(game, ResourceKind.Disc, ResourceStore.MaxDiscs, Image("disc10.png", 5)));
        resources.ImportAt(game, ResourceKind.FrontCover, 0, Image("cover.png", 6));
        resources.ImportAt(game, ResourceKind.FrontCover, 0, Image("cover2.png", 7));
        Assert.Single(resources.List(game), item => item.Kind == ResourceKind.FrontCover);
        // Cover and manual are separate resources.
        resources.ImportAt(game, ResourceKind.Manual, 0, Image("manual.png", 8));
        Assert.NotEqual(resources.FindPresentationSource(game, ResourceKind.FrontCover)!.Hash, resources.FindPresentationSource(game, ResourceKind.Manual)!.Hash);
    }

    [Fact]
    public void APcGameCanLiveOnAnotherConsolesShelfAndStillRunAsAPcGame()
    {
        var (database, profile, games) = Library();
        long delta = games["Delta"];
        Assert.Equal(PhysicalFormats.CodeCardKey, database.PhysicalFormats.Assign(Game(database, profile, delta)).Format.Key);

        database.Shelves.SetDisplayPlatform(delta, "PlayStation 2");
        var rows = database.Shelves.Rows(profile);
        Assert.Contains(rows, row => row.Name == "PlayStation 2" && row.Games.Any(game => game.Id == delta));
        Assert.DoesNotContain(rows, row => row.Name == "Windows");
        // The XMB categories follow the shelves.
        Assert.Contains(database.Xmb.Categories(profile), row => row.Name == "PlayStation 2");
        // Its format is the one of the console it stands with, and it still runs as the PC game it is.
        var entry = Game(database, profile, delta);
        Assert.Equal("dvd-case", database.PhysicalFormats.Assign(entry).Format.Key);
        Assert.Equal(("Windows", GameSource.Windows), (entry.Platform, entry.Source));

        // Back on its own shelf: its own platform or null.
        database.Shelves.SetDisplayPlatform(delta, "windows");
        Assert.Null(database.Shelves.DisplayPlatform(delta));
        database.Shelves.SetDisplayPlatform(delta, "PlayStation 2");
        database.Shelves.SetDisplayPlatform(delta, null);
        Assert.Empty(database.Shelves.DisplayPlatforms());
        Assert.Throws<ArgumentException>(() => database.Shelves.SetDisplayPlatform(999, "PlayStation 2"));

        // The display platform is in backups and goes with its game.
        database.Shelves.SetDisplayPlatform(delta, "GameCube");
        string backup = Path.Combine(_temp.FullName, "display" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        database.Shelves.SetDisplayPlatform(delta, null);
        database.Backups.Restore(backup);
        Assert.Equal("GameCube", database.Shelves.DisplayPlatform(delta));
        database.Library.Remove(delta);
        Assert.Empty(database.Shelves.DisplayPlatforms());
    }

    [Fact]
    public void TabsFollowThePhysicalFormat()
    {
        PhysicalAssignment Assignment(string key, int media) => new(PhysicalFormats.Find(key)!, media, true, PhysicalFormats.Find(key)!);
        string[] Names(string key, int media) => ResourceCatalog.Tabs(Assignment(key, media)).Select(tab => tab.English).ToArray();

        var multi = Names("cd-jewel-multi", 2);
        Assert.Contains("Disc 1", multi);
        Assert.Contains("Disc 2", multi);
        Assert.DoesNotContain("Inside", multi);
        // No booklet tab: the digital booklet prints the front cover.
        Assert.DoesNotContain("Booklet", multi);
        // No full cover tab either: its shape still serves to cut the front and back out of the full covers found.
        Assert.DoesNotContain("Full cover", multi);
        Assert.Null(ResourceCatalog.FullCoverAspect(Assignment("code-card", 0)));
        Assert.Equal((142f * 2 + 10) / 125, ResourceCatalog.FullCoverAspect(Assignment("cd-jewel", 1))!.Value, 2);
        Assert.Equal(92 / 43f, ResourceCatalog.Tabs(Assignment("cd-jewel", 1)).Single(tab => tab.Kind == ResourceKind.Card).Aspect, 3);
        Assert.Equal([0, 1], ResourceCatalog.Tabs(Assignment("cd-jewel-multi", 2)).Where(tab => tab.Kind == ResourceKind.Disc).Select(tab => tab.Slot).ToArray());

        var cartridge = ResourceCatalog.Tabs(Assignment("n64-box", 1));
        Assert.Contains(cartridge, tab => tab.English == "Cartridge label" && !tab.Round);
        Assert.DoesNotContain(cartridge, tab => tab.English.StartsWith("Disc", StringComparison.Ordinal));
        Assert.Contains("UMD", Names("psp-case", 1));

        var card = Names(PhysicalFormats.CodeCardKey, 0);
        Assert.DoesNotContain("Spine", card);
        Assert.DoesNotContain(card, name => name.StartsWith("Disc", StringComparison.Ordinal));
        // Real proportions: a Switch cover is taller than wide, a disc is round, a spine is thin.
        var tabs = ResourceCatalog.Tabs(Assignment("switch-case", 1));
        Assert.InRange(tabs.Single(tab => tab.Kind == ResourceKind.FrontCover).Aspect, 0.55f, 0.65f);
        Assert.True(ResourceCatalog.Tabs(Assignment("cd-jewel", 1)).Single(tab => tab.Kind == ResourceKind.Disc).Round);
        Assert.True(tabs.Single(tab => tab.Kind == ResourceKind.Spine).Aspect < 0.1f);
        Assert.Equal(ResourceKind.FrontCover, tabs[ResourceCatalog.Default(tabs)].Kind);
        Assert.Equal(ResourceKind.Logo, tabs[ResourceCatalog.Default(tabs, ResourceKind.Logo)].Kind);
    }

    [Fact]
    public void ProvidersKeepTheUsersOrderAndKeysAreEncrypted()
    {
        var (database, _, _) = Library();
        Assert.Equal(["launchbox", "steamgriddb", "commons", "musicbrainz", "discogs", "bing"], database.Providers.Order().Select(item => item.Provider.Id).ToArray());
        database.Providers.Save([("musicbrainz", true), ("commons", false)]);
        Assert.Equal(["musicbrainz", "commons", "launchbox", "steamgriddb", "discogs", "bing"], database.Providers.Order().Select(item => item.Provider.Id).ToArray());
        Assert.Equal(["musicbrainz", "launchbox", "steamgriddb", "discogs", "bing"], database.Providers.Enabled().Select(provider => provider.Id).ToArray());
        Assert.Throws<ArgumentException>(() => database.Providers.Save([("unknown", true)]));
        Assert.Throws<ArgumentException>(() => database.Providers.Save([("commons", true), ("commons", false)]));

        var credentials = database.Credentials;
        Assert.False(credentials.Has("steamgriddb"));
        credentials.Set("steamgriddb", "  key-0123456789abcdef  ");
        Assert.Equal("key-0123456789abcdef", credentials.Get("steamgriddb"));
        Assert.DoesNotContain("0123456789abcdef", credentials.StoredText());
        // A new instance reads the same file; open providers take no key.
        Assert.Equal("key-0123456789abcdef", new ProviderCredentials(_temp.FullName).Get("steamgriddb"));
        Assert.Throws<ArgumentException>(() => credentials.Set("commons", "x"));
        Assert.Throws<ArgumentException>(() => credentials.Set("discogs", "bad\nvalue"));
        credentials.Set("steamgriddb", null);
        Assert.Null(credentials.Get("steamgriddb"));

        // Keys never travel in backups: they are not in the database.
        credentials.Set("discogs", "token-xyz");
        string backup = Path.Combine(_temp.FullName, "keys" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        Assert.DoesNotContain("token-xyz", System.Text.Encoding.UTF8.GetString(File.ReadAllBytes(backup)));
    }

    [Fact]
    public async Task ProvidersSearchThroughOneInterfaceAndOnlyTheirOwnServers()
    {
        var requests = new List<HttpRequestMessage>();
        using var client = new HttpClient(new Routes(request =>
        {
            requests.Add(request);
            string url = request.RequestUri!.AbsoluteUri;
            if (url.Contains("steamgriddb.com/api/v2/grids/steam/1145360"))
                return Json("""{"success":true,"data":[{"id":7,"url":"https://cdn2.steamgriddb.com/grid/a.png","thumb":"https://cdn2.steamgriddb.com/thumb/a.jpg","width":600,"height":900,"author":{"name":"Ana"}},{"id":8,"url":"https://evil.example/b.png","thumb":"https://evil.example/b.jpg","width":600,"height":900}]}""");
            if (url.Contains("discogs.com/database/search"))
                return Json("""{"results":[{"title":"Darren Korb - Hades","cover_image":"https://i.discogs.com/c.jpg","thumb":"https://i.discogs.com/t.jpg","uri":"/release/1"}]}""");
            if (url.Contains("musicbrainz.org/ws/2/release"))
                return Json("""{"releases":[{"id":"79041715-52a4-46a8-b061-06d371a49337","score":100,"title":"Hades: Original Soundtrack"},{"id":"00000000-0000-0000-0000-000000000001","score":20,"title":"Other"}]}""");
            if (url.Contains("coverartarchive.org/release/79041715"))
                // Like the real archive, the links come as http:// (the back one only with "large" and "small").
                return Json("""{"images":[{"front":true,"back":false,"image":"http://coverartarchive.org/release/x/1.jpg","thumbnails":{"500":"http://coverartarchive.org/release/x/1-500.jpg","1200":"http://coverartarchive.org/release/x/1-1200.jpg"}},{"front":false,"back":true,"image":"http://coverartarchive.org/release/x/2.jpg","thumbnails":{"large":"http://coverartarchive.org/release/x/2-500.jpg"}},{"front":true,"back":false,"image":"http://evil.example/3.jpg","thumbnails":{}}]}""");
            return (HttpStatusCode.NotFound, new StringContent(""));
        }));
        // The web search has its own test (it would reach Bing here).
        var providers = ArtworkProviders.All.Where(provider => provider.Id != "bing").ToArray();
        var query = new ArtworkQuery("Hades", "Windows", SteamAppId: 1145360, Artist: "Darren Korb");

        // Without keys the providers that need one are not contacted.
        var noKeys = await ArtworkProviders.SearchAsync(client, providers.Where(provider => provider.Id != "commons"), query,
            ArtworkRequest.For(ResourceKind.FrontCover), _ => null);
        Assert.Empty(requests);
        Assert.Equal(ProviderOutcomeKind.NeedsCredential, noKeys.Outcomes.Single(outcome => outcome.Provider == "steamgriddb").Kind);
        // LaunchBox needs its local copy first.
        Assert.Equal(ProviderOutcomeKind.NeedsDownload, noKeys.Outcomes.Single(outcome => outcome.Provider == "launchbox").Kind);

        var grids = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("steamgriddb")!], query,
            ArtworkRequest.For(ResourceKind.FrontCover), id => id == "steamgriddb" ? "secret" : null);
        var grid = Assert.Single(grids.Candidates);
        Assert.Equal(("Bearer", "secret"), (requests[0].Headers.Authorization!.Scheme, requests[0].Headers.Authorization!.Parameter));
        Assert.Contains("dimensions=600x900", requests[0].RequestUri!.Query);
        Assert.Equal((600, 900, "https://www.steamgriddb.com/grid/7"), (grid.Width, grid.Height, grid.Page!.AbsoluteUri));
        // A card asks for the wide grids (92:43), and a vertical one that comes back anyway is left out.
        var cards = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("steamgriddb")!], query,
            ArtworkRequest.For(ResourceKind.Card), id => id == "steamgriddb" ? "secret" : null);
        Assert.Contains("dimensions=920x430", requests.Last().RequestUri!.Query);
        Assert.Empty(cards.Candidates);
        // Screenshots are not asked of SteamGridDB: its heroes are backgrounds.
        Assert.False(ArtworkProviders.Find("steamgriddb")!.Supports(ArtworkRequest.For(ResourceKind.Screenshot)));
        Assert.True(ArtworkProviders.Find("steamgriddb")!.Supports(ArtworkRequest.For(ResourceKind.Background)));

        var album = await ArtworkProviders.SearchAsync(client, providers, query, ArtworkRequest.ForAlbum(MusicArt.Cover),
            id => id == "discogs" ? "token" : null);
        Assert.Equal(["musicbrainz", "discogs"], album.Candidates.Select(item => item.Provider).ToArray());
        Assert.Equal("https://coverartarchive.org/release/x/1-1200.jpg", album.Candidates[0].Image.AbsoluteUri);
        Assert.Equal("Discogs token=token", requests.Last().Headers.Authorization!.ToString());
        var back = await ArtworkProviders.SearchAsync(client, providers, query, ArtworkRequest.ForAlbum(MusicArt.Back), _ => null);
        var backCover = Assert.Single(back.Candidates);
        Assert.Equal(("https://coverartarchive.org/release/x/2.jpg", "https://coverartarchive.org/release/x/2-500.jpg"),
            (backCover.Image.AbsoluteUri, backCover.Thumbnail.AbsoluteUri));

        // A provider that refuses the key says so instead of failing silently.
        using var refusing = new HttpClient(new Routes(_ => (HttpStatusCode.Unauthorized, new StringContent("{}"))));
        var refused = await ArtworkProviders.SearchAsync(refusing, [ArtworkProviders.Find("steamgriddb")!], query,
            ArtworkRequest.For(ResourceKind.Logo), _ => "wrong");
        Assert.Equal(ProviderOutcomeKind.Rejected, refused.Outcomes.Single().Kind);
    }

    [Fact]
    public async Task MusicBrainzVinylSearchOnlyOffersMediumArtFromVinylEditions()
    {
        using var client = new HttpClient(new Routes(request =>
        {
            var uri = request.RequestUri!;
            if (uri.Host == "musicbrainz.org")
            {
                Assert.Contains("format:", Uri.UnescapeDataString(uri.Query));
                return Json("""
                    {"releases":[
                      {"id":"00000000-0000-0000-0000-000000000001","score":100,"media":[{"format":"CD"}]},
                      {"id":"00000000-0000-0000-0000-000000000002","score":100,"media":[{"format":"12\" Vinyl"},{"format":"CD"}]},
                      {"id":"00000000-0000-0000-0000-000000000003","score":100,"media":[{"format":"12\" Vinyl"}]}
                    ]}
                    """);
            }
            Assert.EndsWith("000000000003", uri.AbsolutePath);
            return Json("""
                {"images":[
                  {"front":true,"types":["Front"],"image":"http://coverartarchive.org/cover.jpg"},
                  {"types":["Medium"],"image":"http://coverartarchive.org/label.jpg"}
                ]}
                """);
        }));

        var result = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("musicbrainz")!],
            new ArtworkQuery("Example album"), ArtworkRequest.ForAlbum(MusicArt.Vinyl), _ => null);
        Assert.Equal("https://coverartarchive.org/label.jpg", Assert.Single(result.Candidates).Image.AbsoluteUri);
    }

    [Theory]
    [InlineData(MusicArt.Cover, true)]
    [InlineData(MusicArt.Back, false)]
    public async Task MusicBrainzRetriesWithoutArtistAndOnlyUsesTheReleaseGroupForFrontCovers(MusicArt art, bool useGroup)
    {
        var calls = new List<string>();
        using var client = new HttpClient(new Routes(request =>
        {
            var uri = request.RequestUri!;
            calls.Add(uri.AbsolutePath);
            if (uri.Host == "musicbrainz.org")
                return Uri.UnescapeDataString(uri.Query).Contains("artist:")
                    ? Json("""{"releases":[]}""")
                    : Json("""
                        {"releases":[{"id":"00000000-0000-0000-0000-000000000001","score":100,
                            "release-group":{"id":"00000000-0000-0000-0000-000000000002"}}]}
                        """);
            return uri.AbsolutePath.StartsWith("/release-group/")
                ? Json("""{"images":[{"front":true,"image":"https://coverartarchive.org/group.jpg"}]}""")
                : (HttpStatusCode.NotFound, new StringContent(""));
        }));

        var result = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("musicbrainz")!],
            new ArtworkQuery("Example album", Artist: "Local credit"), ArtworkRequest.ForAlbum(art), _ => null);
        Assert.Equal(2, calls.Count(path => path == "/ws/2/release/"));
        Assert.Equal(useGroup, calls.Any(path => path.StartsWith("/release-group/")));
        if (useGroup)
            Assert.Equal("https://coverartarchive.org/group.jpg", Assert.Single(result.Candidates).Image.AbsoluteUri);
        else
            Assert.Equal(ProviderOutcomeKind.Empty, Assert.Single(result.Outcomes).Kind);
    }

    [Fact]
    public async Task CoverArtArchiveKeepsResultsAndContinuesAfterAnEditionFails()
    {
        using var client = new HttpClient(new Routes(request =>
        {
            var uri = request.RequestUri!;
            if (uri.Host == "musicbrainz.org")
                return Json("""
                    {"releases":[
                      {"id":"00000000-0000-0000-0000-000000000001","score":100},
                      {"id":"00000000-0000-0000-0000-000000000002","score":100},
                      {"id":"00000000-0000-0000-0000-000000000003","score":100}
                    ]}
                    """);
            char edition = uri.AbsolutePath[^1];
            return edition == '2'
                ? (HttpStatusCode.ServiceUnavailable, new StringContent("{}"))
                : Json($$$"""{"images":[{"front":true,"image":"https://coverartarchive.org/{{{edition}}}.jpg"}]}""");
        }));

        var result = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("musicbrainz")!],
            new ArtworkQuery("Example album"), ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        Assert.Equal(["/1.jpg", "/3.jpg"], result.Candidates.Select(candidate => candidate.Image.AbsolutePath));
        Assert.Equal(ProviderOutcomeKind.Found, Assert.Single(result.Outcomes).Kind);
    }

    [Fact]
    public async Task DownloadsAreRealImagesFromTheProvidersServers()
    {
        byte[] png = File.ReadAllBytes(Image("ok.png", 9));
        using var client = new HttpClient(new Routes(request => request.RequestUri!.AbsolutePath.EndsWith("text.png", StringComparison.Ordinal)
            ? (HttpStatusCode.OK, new StringContent("<html>"))
            : (HttpStatusCode.OK, new ByteArrayContent(png))));
        ArtworkCandidate Candidate(string url, string? sha1 = null) =>
            new("steamgriddb", "x", new Uri(url), new Uri(url), 1, 1, "", null) { Sha1 = sha1 };

        var (bytes, extension) = await ArtworkProviders.DownloadAsync(client, Candidate("https://cdn2.steamgriddb.com/grid/ok.png"));
        Assert.Equal(png, bytes);
        Assert.Equal(".png", extension);
        await Assert.ThrowsAsync<ArgumentException>(() => ArtworkProviders.DownloadAsync(client, Candidate("https://example.com/ok.png")));
        await Assert.ThrowsAsync<InvalidDataException>(() => ArtworkProviders.DownloadAsync(client, Candidate("https://cdn2.steamgriddb.com/text.png")));
        await Assert.ThrowsAsync<InvalidDataException>(() => ArtworkProviders.DownloadAsync(client, Candidate("https://cdn2.steamgriddb.com/grid/ok.png", new string('0', 40))));
        Assert.Equal(".png", (await ArtworkProviders.DownloadAsync(client,
            Candidate("https://cdn2.steamgriddb.com/grid/ok.png", Convert.ToHexString(SHA1.HashData(png))))).Extension);
    }

    [Fact]
    public void EveryEvaluatedProviderHasADecisionAndTheIntegratedOnesExist()
    {
        Assert.Equal(9, ArtworkProviders.Evaluated.Count);
        foreach (var evaluation in ArtworkProviders.Evaluated)
        {
            Assert.False(string.IsNullOrWhiteSpace(evaluation.Spanish));
            Assert.False(string.IsNullOrWhiteSpace(evaluation.English));
            bool integrated = evaluation.Decision is ProviderDecision.Integrated or ProviderDecision.IntegratedWithCredential;
            Assert.Equal(integrated, ArtworkProviders.Find(evaluation.Id) is not null);
            if (integrated)
                Assert.Equal(evaluation.Decision == ProviderDecision.IntegratedWithCredential,
                    ArtworkProviders.Find(evaluation.Id)!.Access == ProviderAccess.Credential);
        }
    }

    [Fact]
    public async Task LaunchBoxIsIndexedFromItsDumpAndSearchedOnTheComputer()
    {
        string archive = Path.Combine(_temp.FullName, "Metadata.zip");
        using (var zip = System.IO.Compression.ZipFile.Open(archive, System.IO.Compression.ZipArchiveMode.Create))
        using (var writer = new StreamWriter(zip.CreateEntry("Metadata.xml").Open()))
            writer.Write("""
                <?xml version="1.0" standalone="yes"?>
                <LaunchBox>
                  <Game><Name>God of War</Name><DatabaseID>10</DatabaseID><Platform>Sony Playstation 4</Platform><Genres /></Game>
                  <Game><Name>God of War</Name><DatabaseID>11</DatabaseID><Platform>Sony Playstation 2</Platform></Game>
                  <Game><Name>Pokémon: Red Version</Name><DatabaseID>12</DatabaseID><Platform>Nintendo Game Boy</Platform></Game>
                  <Platform><Name>Sony Playstation 4</Name></Platform>
                  <GameAlternateName><AlternateName>GoW 2018</AlternateName><DatabaseID>10</DatabaseID></GameAlternateName>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>fanart.jpg</FileName><Type>Fanart - Box - Front</Type><CRC32>1</CRC32></GameImage>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>front-eu.jpg</FileName><Type>Box - Front</Type><Region>Europe</Region></GameImage>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>front-us.jpg</FileName><Type>Box - Front</Type><Region>North America</Region></GameImage>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>back-us.jpg</FileName><Type>Box - Back</Type><Region>North America</Region></GameImage>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>spine-us.jpg</FileName><Type>Box - Spine</Type><Region>North America</Region></GameImage>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>disc-us.png</FileName><Type>Disc</Type><Region>North America</Region></GameImage>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>box3d.png</FileName><Type>Box - 3D</Type></GameImage>
                  <GameImage><DatabaseID>10</DatabaseID><FileName>../escape.jpg</FileName><Type>Box - Front</Type></GameImage>
                  <GameImage><DatabaseID>11</DatabaseID><FileName>ps2-front.jpg</FileName><Type>Box - Front</Type><Region>North America</Region></GameImage>
                </LaunchBox>
                """);
        var index = new LaunchBoxIndex(_temp.FullName);
        Assert.False(index.Available);
        var steps = new List<LaunchBoxStep>();
        index.Build(archive, new SyncProgress(item => steps.Add(item.Step)));
        Assert.True(index.Available);
        Assert.Equal(LaunchBoxStep.Ready, steps.Last());
        Assert.Equal((3L, 7L), (index.Summary()!.Games, index.Summary()!.Images));

        // The shown platform decides the game; the preferred region and real scans come first; unsafe names are skipped.
        var fronts = index.Find(new ArtworkQuery("God of War (USA)", "PlayStation 4", Region: "USA"), ArtworkRequest.For(ResourceKind.FrontCover));
        Assert.Equal(["front-us.jpg", "front-eu.jpg", "fanart.jpg"], fronts.Select(item => item.Image.Segments.Last()).ToArray());
        Assert.All(fronts, item => Assert.Equal(LaunchBoxIndex.ImageHost, item.Image.Host));
        Assert.Equal(("North America", ArtworkVariant.Scan), (fronts[0].Region, fronts[0].Variant));
        Assert.Equal(ArtworkVariant.FanArt, fronts[2].Variant);
        Assert.Equal("ps2-front.jpg", index.Find(new ArtworkQuery("God of War", "PlayStation 2", OtherPlatform: "PlayStation 4"),
            ArtworkRequest.For(ResourceKind.FrontCover)).Single().Image.Segments.Last());
        // Other names, accents and subtitles.
        Assert.NotEmpty(index.Find(new ArtworkQuery("GoW 2018", "PlayStation 4"), ArtworkRequest.For(ResourceKind.Spine)));
        Assert.Equal(("pokemon red version", "legend of zelda"), (LaunchBoxIndex.Fold("Pokémon: Red Version"), LaunchBoxIndex.Fold("The Legend of Zelda")));
        Assert.Empty(index.Find(new ArtworkQuery("God of War", "PlayStation 4"), ArtworkRequest.For(ResourceKind.Manual)));

        // A set gathers one region's front, back, spine and disc.
        var set = index.Sets(new ArtworkQuery("God of War", "PlayStation 4", Region: "USA")).First();
        Assert.Equal("North America", set.Region);
        Assert.Equal([ResourceKind.FrontCover, ResourceKind.BackCover, ResourceKind.Spine, ResourceKind.Disc], set.Pieces.Select(piece => piece.Kind).ToArray());

        // Through the common search, with the local copy.
        var found = await ArtworkProviders.SearchAsync(new HttpClient(), [ArtworkProviders.Find("launchbox")!],
            new ArtworkQuery("God of War", "PlayStation 4"), ArtworkRequest.For(ResourceKind.Disc), _ => null, launchBox: index);
        Assert.Equal("disc-us.png", Assert.Single(found.Candidates).Image.Segments.Last());
        Assert.True(LaunchBoxIndex.PlatformMatches("Nintendo GameCube", "GameCube") && LaunchBoxIndex.PlatformMatches("Microsoft Xbox 360", "Xbox 360")
            && !LaunchBoxIndex.PlatformMatches("Sony Playstation 2", "PlayStation"));
    }

    [Fact]
    public void TheWebSearchReadsBingsResultsAndOnlyPublicHttpsImages()
    {
        string page = """
            <a class="iusc" m="{&quot;murl&quot;:&quot;https://cdn.mobygames.com/covers/1-front.jpg&quot;,&quot;turl&quot;:&quot;https://tse1.mm.bing.net/th?id=1&quot;,&quot;purl&quot;:&quot;https://www.mobygames.com/game/1&quot;,&quot;t&quot;:&quot;God of War &amp;amp; cover&quot;}" href="#">
            <div class="img_cont hoff"><img class="mimg" height="300" width="200" src="https://tse1.mm.bing.net/th?id=1"></div>
            <a class="iusc" m="{&quot;murl&quot;:&quot;http://insecure.example/a.jpg&quot;,&quot;turl&quot;:&quot;https://tse1.mm.bing.net/th?id=2&quot;}" href="#">
            """;
        var found = BingImagesProvider.Parse(page);
        var item = Assert.Single(found);
        Assert.Equal(("https://cdn.mobygames.com/covers/1-front.jpg", "www.mobygames.com", ArtworkVariant.Web),
            (item.Image.AbsoluteUri, item.Region, item.Variant));
        // The thumbnail's size gives the shape: a cover is not a spine nor a card; an unknown shape passes.
        Assert.Equal(200 / 300f, item.Shape, 3);
        Assert.False(ArtworkProviders.Fits(ArtworkRequest.For(ResourceKind.Spine), item));
        Assert.False(ArtworkProviders.Fits(ArtworkRequest.For(ResourceKind.Card), item));
        Assert.True(ArtworkProviders.Fits(ArtworkRequest.For(ResourceKind.FrontCover), item));
        Assert.True(ArtworkProviders.Fits(ArtworkRequest.For(ResourceKind.Spine), item with { Shape = 30 / 400f }));
        Assert.True(ArtworkProviders.Fits(ArtworkRequest.For(ResourceKind.Card), item with { Shape = 920 / 430f }));
        Assert.True(ArtworkProviders.Fits(ArtworkRequest.For(ResourceKind.Card), item with { Shape = 0 }));
        Assert.Throws<MetadataThrottledException>(() => BingImagesProvider.Parse("<html>Please solve this captcha</html>"));
        Assert.Empty(BingImagesProvider.Parse("<html>no results</html>"));
        var bing = ArtworkProviders.Find("bing")!;
        Assert.True(bing.Serves(new Uri("https://cdn.mobygames.com/a.jpg")));
        Assert.False(bing.Serves(new Uri("https://127.0.0.1/a.jpg")) || bing.Serves(new Uri("https://localhost/a.jpg"))
            || bing.Serves(new Uri("http://cdn.mobygames.com/a.jpg")) || bing.Serves(new Uri("https://nas.local/a.jpg")));
        Assert.Equal("Hades Windows front cover", BingImagesProvider.Terms(new ArtworkQuery("Hades", "Windows", Part: "front cover"),
            ArtworkRequest.For(ResourceKind.FrontCover)));
    }

    [Fact]
    public void EachImageRemembersWhereItCameFrom()
    {
        var (database, _, games) = Library();
        long game = games["Alpha"];
        using (var input = File.OpenRead(Image("front.png", 11)))
            database.Resources.ImportAt(game, ResourceKind.FrontCover, 0, "front.png", input,
                origin: new ResourceOrigin("launchbox", "https://images.launchbox-app.com/front-us.jpg", "North America · scan"));
        Assert.Equal(new ResourceOrigin("launchbox", "https://images.launchbox-app.com/front-us.jpg", "North America · scan"),
            database.Resources.Origin(game, ResourceKind.FrontCover));
        // A local file has no provider.
        database.Resources.ImportAt(game, ResourceKind.BackCover, 0, Image("back.png", 12));
        Assert.Null(database.Resources.Origin(game, ResourceKind.BackCover));
    }

    [Fact]
    public void PcGamesFollowTheDefaultUnlessTheyChooseTheirOwnFormat()
    {
        var (database, profile, games) = Library();
        var formats = database.PhysicalFormats;
        string Key(string title) => formats.Assign(Game(database, profile, games[title])).Format.Key;
        GameEntry Entry(GameSource source, string platform, string edition = "") => new(1, source, "x", "Game", platform, edition);

        Assert.True(PhysicalFormats.IsPc(Entry(GameSource.Steam, "")) && PhysicalFormats.IsPc(Entry(GameSource.Rom, "MS-DOS")));
        Assert.False(PhysicalFormats.IsPc(Entry(GameSource.Rom, "PlayStation")) || PhysicalFormats.IsPc(Entry(GameSource.Cloud, "Xbox")));
        // The digital booklet by default, as before; the big box when Settings asks for it.
        Assert.Equal(PcPresentation.Booklet, formats.PcDefault);
        Assert.Equal(PhysicalFormats.CodeCardKey, Key("Delta"));
        formats.PcDefault = PcPresentation.BigBox;
        Assert.Equal(PcPresentation.BigBox, formats.PcDefault);
        Assert.Equal("pc-bigbox", Key("Delta"));
        Assert.Equal("cd-jewel", Key("Alpha"));
        // The edition in the metadata still wins, and a PC ROM follows the default instead of the virtual case.
        Assert.Equal("dvd-case", PhysicalFormats.Propose(Entry(GameSource.Steam, "Windows", "DVD"), new GameDetails(), PcPresentation.BigBox).Key);
        Assert.Equal(PhysicalFormats.CodeCardKey, PhysicalFormats.Propose(Entry(GameSource.Rom, "DOS"), new GameDetails()).Key);
        Assert.Equal(PhysicalFormats.VirtualCaseKey, PhysicalFormats.Propose(Entry(GameSource.Rom, "Amiga"), new GameDetails(), PcPresentation.BigBox).Key);
        // A game's own choice (the «3D box» switch) ignores the default.
        formats.Choose(games["Delta"], PhysicalFormats.CodeCardKey);
        Assert.Equal(PhysicalFormats.CodeCardKey, Key("Delta"));
        formats.PcDefault = PcPresentation.Booklet;
        formats.Choose(games["Delta"], "pc-bigbox");
        Assert.Equal("pc-bigbox", Key("Delta"));
    }

    private sealed class SyncProgress(Action<LaunchBoxProgress> report) : IProgress<LaunchBoxProgress>
    {
        public void Report(LaunchBoxProgress value) => report(value);
    }

    private static (HttpStatusCode, HttpContent) Json(string text) => (HttpStatusCode.OK, new StringContent(text));

    private sealed class Routes(Func<HttpRequestMessage, (HttpStatusCode Status, HttpContent Content)> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var (status, content) = answer(request);
            return Task.FromResult(new HttpResponseMessage(status) { RequestMessage = request, Content = content });
        }
    }

    private static GameEntry Game(LauncherDatabase database, long profile, long id) => database.Library.ListAll(profile).Single(game => game.Id == id);

    private (LauncherDatabase Database, long Profile, Dictionary<string, long> Games) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", Settings);
        string File(string name)
        {
            string path = Path.Combine(_temp.FullName, name);
            System.IO.File.WriteAllText(path, "game");
            return path;
        }
        database.Library.Import(new GameImport(GameSource.Rom, File("alpha.cue"), "PlayStation", Title: "Alpha"));
        database.Library.Import(new GameImport(GameSource.Windows, File("delta.exe"), "Windows", Title: "Delta"));
        return (database, profile, database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id));
    }

    /// <summary>A distinct 1×1 PNG per seed.</summary>
    private string Image(string name, byte seed)
    {
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");
        // Different bytes after IEND keep the image valid and its content distinct.
        string path = Path.Combine(_temp.FullName, name);
        File.WriteAllBytes(path, [.. png, seed]);
        return path;
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>
/// R7-07.2: the providers that need no key, against the real services, and the answers of the ones that need one.
/// Category Live: not part of Test.ps1; run with scripts/ProvidersLive.ps1 (needs a connection).
/// </summary>
[Trait("Category", "Live")]
public sealed class ResourceProvidersLiveTests
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(30) };

    [Fact]
    public async Task MusicBrainzAndTheCoverArtArchiveFindARealSoundtrackCover()
    {
        var result = await ArtworkProviders.SearchAsync(Client, [ArtworkProviders.Find("musicbrainz")!],
            new ArtworkQuery("Hades: Original Soundtrack", Artist: "Darren Korb"), ArtworkRequest.ForAlbum(MusicArt.Cover), _ => null);
        var cover = Assert.IsType<ArtworkCandidate>(result.Candidates.FirstOrDefault());
        var (bytes, extension) = await ArtworkProviders.DownloadAsync(Client, cover, thumbnail: true);
        Assert.True(bytes.Length > 1000);
        Assert.Contains(extension, new[] { ".jpg", ".png" });
    }

    [Fact]
    public async Task MusicBrainzAndTheCoverArtArchiveFindRealVinylRecordArt()
    {
        var result = await ArtworkProviders.SearchAsync(Client, [ArtworkProviders.Find("musicbrainz")!],
            new ArtworkQuery("Abbey Road", Artist: "The Beatles"), ArtworkRequest.ForAlbum(MusicArt.Vinyl), _ => null);
        Assert.Equal(ProviderOutcomeKind.Found, Assert.Single(result.Outcomes).Kind);
        var (bytes, extension) = await ArtworkProviders.DownloadAsync(Client, result.Candidates[0], thumbnail: true);
        Assert.True(bytes.Length > 1000);
        Assert.Contains(extension, new[] { ".jpg", ".png" });
    }

    [Fact]
    public async Task CommonsFindsRealCc0Artwork()
    {
        var result = await ArtworkProviders.SearchAsync(Client, [ArtworkProviders.Find("commons")!],
            new ArtworkQuery("Compact Disc"), ArtworkRequest.For(ResourceKind.Disc), _ => null);
        Assert.Equal(ProviderOutcomeKind.Found, result.Outcomes.Single().Kind);
        Assert.All(result.Candidates, candidate => Assert.Equal(CommonsArtwork.License, candidate.License));
    }

    [Fact]
    public async Task LaunchBoxDownloadsItsRealDatabaseAndFindsABoxWithItsPieces()
    {
        var folder = Directory.CreateTempSubdirectory("launcher-launchbox-live-");
        try
        {
            var index = new LaunchBoxIndex(folder.FullName);
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            await index.UpdateAsync(client);
            Assert.True(index.Summary()!.Games > 100_000);
            var query = new ArtworkQuery("God of War", "PlayStation 4", Region: "USA");
            var fronts = index.Find(query, ArtworkRequest.For(ResourceKind.FrontCover));
            Assert.True(fronts.Count >= 3);
            Assert.Contains(index.Sets(query), set => set.Pieces.Count >= 3);
            var (bytes, extension) = await ArtworkProviders.DownloadAsync(Client, fronts[0]);
            Assert.True(bytes.Length > 10_000);
            Assert.Contains(extension, new[] { ".jpg", ".png" });
        }
        finally
        {
            try { folder.Delete(recursive: true); }
            catch (IOException) { }
        }
    }

    [Fact]
    public async Task BingFindsRealImagesOnTheWeb()
    {
        var result = await ArtworkProviders.SearchAsync(Client, [ArtworkProviders.Find("bing")!],
            new ArtworkQuery("Hades", "Windows", Part: "logo"), ArtworkRequest.For(ResourceKind.Logo), _ => null);
        Assert.Equal(ProviderOutcomeKind.Found, result.Outcomes.Single().Kind);
        Assert.True(result.Candidates.Count >= 5);
        var (bytes, _) = await ArtworkProviders.DownloadAsync(Client, result.Candidates[0], thumbnail: true);
        Assert.True(bytes.Length > 500);
    }

    [Theory]
    [InlineData("https://www.steamgriddb.com/api/v2/search/autocomplete/hades", HttpStatusCode.Unauthorized)]
    [InlineData("https://api.discogs.com/database/search?q=hades&type=release", HttpStatusCode.Unauthorized)]
    [InlineData("https://api.screenscraper.fr/api2/jeuInfos.php?output=json&romnom=test.zip&systemeid=1", HttpStatusCode.Forbidden)]
    public async Task ProvidersThatNeedCredentialsRefuseWithoutThem(string url, HttpStatusCode expected)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("ProjectLauncher/0.1 (personal desktop artwork)");
        using var response = await Client.SendAsync(request);
        Assert.Equal(expected, response.StatusCode);
    }
}
