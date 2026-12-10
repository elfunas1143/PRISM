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
        Assert.Contains("Inside", multi);
        Assert.Contains("Booklet", multi);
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
        Assert.Equal(["commons", "steamgriddb", "musicbrainz", "discogs"], database.Providers.Order().Select(item => item.Provider.Id).ToArray());
        database.Providers.Save([("musicbrainz", true), ("commons", false)]);
        Assert.Equal(["musicbrainz", "commons", "steamgriddb", "discogs"], database.Providers.Order().Select(item => item.Provider.Id).ToArray());
        Assert.Equal(["musicbrainz", "steamgriddb", "discogs"], database.Providers.Enabled().Select(provider => provider.Id).ToArray());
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
                return Json("""{"images":[{"front":true,"back":false,"image":"https://coverartarchive.org/release/x/1.jpg","thumbnails":{"500":"https://coverartarchive.org/release/x/1-500.jpg","1200":"https://coverartarchive.org/release/x/1-1200.jpg"}},{"front":false,"back":true,"image":"https://coverartarchive.org/release/x/2.jpg","thumbnails":{}}]}""");
            return (HttpStatusCode.NotFound, new StringContent(""));
        }));
        var providers = ArtworkProviders.All;
        var query = new ArtworkQuery("Hades", "Windows", SteamAppId: 1145360, Artist: "Darren Korb");

        // Without keys the providers that need one are not contacted.
        var noKeys = await ArtworkProviders.SearchAsync(client, providers.Where(provider => provider.Id != "commons"), query,
            ArtworkRequest.For(ResourceKind.FrontCover), _ => null);
        Assert.Empty(requests);
        Assert.Equal(ProviderOutcomeKind.NeedsCredential, noKeys.Outcomes.Single(outcome => outcome.Provider == "steamgriddb").Kind);

        var grids = await ArtworkProviders.SearchAsync(client, [ArtworkProviders.Find("steamgriddb")!], query,
            ArtworkRequest.For(ResourceKind.FrontCover), id => id == "steamgriddb" ? "secret" : null);
        var grid = Assert.Single(grids.Candidates);
        Assert.Equal(("Bearer", "secret"), (requests[0].Headers.Authorization!.Scheme, requests[0].Headers.Authorization!.Parameter));
        Assert.Contains("dimensions=600x900", requests[0].RequestUri!.Query);
        Assert.Equal((600, 900, "https://www.steamgriddb.com/grid/7"), (grid.Width, grid.Height, grid.Page!.AbsoluteUri));

        var album = await ArtworkProviders.SearchAsync(client, providers, query, ArtworkRequest.ForAlbum(MusicArt.Cover),
            id => id == "discogs" ? "token" : null);
        Assert.Equal(["musicbrainz", "discogs"], album.Candidates.Select(item => item.Provider).ToArray());
        Assert.EndsWith("1-1200.jpg", album.Candidates[0].Image.AbsoluteUri);
        Assert.Equal("Discogs token=token", requests.Last().Headers.Authorization!.ToString());
        var back = await ArtworkProviders.SearchAsync(client, providers, query, ArtworkRequest.ForAlbum(MusicArt.Back), _ => null);
        Assert.EndsWith("2.jpg", Assert.Single(back.Candidates).Image.AbsoluteUri);

        // A provider that refuses the key says so instead of failing silently.
        using var refusing = new HttpClient(new Routes(_ => (HttpStatusCode.Unauthorized, new StringContent("{}"))));
        var refused = await ArtworkProviders.SearchAsync(refusing, [ArtworkProviders.Find("steamgriddb")!], query,
            ArtworkRequest.For(ResourceKind.Logo), _ => "wrong");
        Assert.Equal(ProviderOutcomeKind.Rejected, refused.Outcomes.Single().Kind);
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
        Assert.Equal(7, ArtworkProviders.Evaluated.Count);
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
    public async Task CommonsFindsRealCc0Artwork()
    {
        var result = await ArtworkProviders.SearchAsync(Client, [ArtworkProviders.Find("commons")!],
            new ArtworkQuery("Compact Disc"), ArtworkRequest.For(ResourceKind.Disc), _ => null);
        Assert.Equal(ProviderOutcomeKind.Found, result.Outcomes.Single().Kind);
        Assert.All(result.Candidates, candidate => Assert.Equal(CommonsArtwork.License, candidate.License));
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
