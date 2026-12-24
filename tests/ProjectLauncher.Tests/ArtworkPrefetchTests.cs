using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ArtworkPrefetchTests : IDisposable
{
    private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-prefetch-test-");
    private int _searches;

    [Fact]
    public async Task FindsWhatTheGamesLackOnceAndNeverReplacesOrBringsBack()
    {
        var (database, profile, game) = Setup(ResourceDownloadMode.Prefetch);
        using var client = new HttpClient();
        var clock = new Clock();
        Task<bool> Next() => database.ArtworkPrefetch.RunNextAsync(client, null, clock, Search, _ => Task.FromResult((Png, ".png")));

        Assert.True(await Next());
        Assert.Equal(ResourceKind.FrontCover, Assert.Single(database.Resources.List(game)).Kind);
        Assert.Equal("launchbox", database.Resources.Origin(game, ResourceKind.FrontCover)!.Provider);
        Assert.Single(database.Downloads.Completed(profile));
        Assert.Equal(1, database.ArtworkPrefetch.Pending);
        // The user chose a logo meanwhile: nothing is searched for it.
        database.Resources.ImportAt(game, ResourceKind.Logo, 0, "mine.png", new MemoryStream([.. Png, 1]));
        int before = _searches;
        Assert.False(await Next());
        Assert.Equal(before, _searches);
        // Removed by the user: it does not come back.
        database.Resources.Remove(game, ResourceKind.FrontCover, 0);
        clock.Now += TimeSpan.FromDays(60);
        Assert.False(await Next());
        Assert.DoesNotContain(database.Resources.List(game), resource => resource.Kind == ResourceKind.FrontCover);
    }

    [Fact]
    public async Task OnDemandLooksForNothingAndSkippedGamesStayOut()
    {
        var (database, profile, _) = Setup(ResourceDownloadMode.OnDemand);
        using var client = new HttpClient();
        Assert.False(await database.ArtworkPrefetch.RunNextAsync(client, null, null, Search, _ => Task.FromResult((Png, ".png"))));
        database.Profiles.UpdateSettings(profile, Settings(ResourceDownloadMode.Prefetch));
        Assert.False(await database.ArtworkPrefetch.RunNextAsync(client, _ => true, null, Search, _ => Task.FromResult((Png, ".png"))));
        Assert.Equal(0, _searches);
    }

    [Fact]
    public async Task WithoutAnAnswerItWaitsAndTriesAgainAndWithNoneItLeavesItForTwoWeeks()
    {
        var (database, _, game) = Setup(ResourceDownloadMode.Prefetch);
        using var client = new HttpClient();
        var clock = new Clock();
        var kind = ProviderOutcomeKind.Offline;
        Task<bool> Next() => database.ArtworkPrefetch.RunNextAsync(client, null, clock, (_, _) =>
        {
            _searches++;
            return Task.FromResult(new ArtworkSearchResult([], [new("bing", kind, 0)]));
        }, _ => throw new InvalidOperationException());
        await Next();
        await Next();
        Assert.Equal(1, _searches);
        kind = ProviderOutcomeKind.Empty;
        for (int step = 0; step < 6; step++)
        {
            clock.Now += TimeSpan.FromMinutes(3);
            await Next();
        }
        Assert.Equal(3, _searches);
        clock.Now += TimeSpan.FromDays(15);
        await Next();
        Assert.Equal(4, _searches);
        Assert.Empty(database.Resources.List(game));
    }

    [Theory]
    [InlineData(ResourceKind.FrontCover, "bing", "Shadow Hearts PS2 cover", 0.7f, true)]
    [InlineData(ResourceKind.FrontCover, "bing", "Shadow of Rome PS2 cover", 0.7f, false)]
    [InlineData(ResourceKind.FrontCover, "bing", "Shadow Hearts wallpaper", 1.7f, false)]
    [InlineData(ResourceKind.Disc, "bing", "Shadow Hearts disc", 1f, true)]
    [InlineData(ResourceKind.Spine, "bing", "Shadow Hearts spine", 0.1f, false)]
    [InlineData(ResourceKind.Spine, "launchbox", "", 0.1f, true)]
    [InlineData(ResourceKind.Background, "launchbox", "", 1.78f, true)]
    public void OnlyResultsOfTheRightShapeAndNameAreUsedWithoutAsking(ResourceKind kind, string provider, string title, float shape, bool used) =>
        Assert.Equal(used, ArtworkPrefetch.Suits(kind, Candidate(provider, title, shape), "Shadow Hearts", 0.71f));

    [Theory]
    [InlineData("Main Theme (OST)", "ost", "Main Theme")]
    [InlineData("OST - Lost Woods", "OST", "Lost Woods")]
    [InlineData("Silent Hill 2 OST - Promise", "Silent Hill 2 OST", "Promise")]
    [InlineData("Lost", "ost", "Lost")]
    [InlineData("OST", "OST", "OST")]
    [InlineData("Theme", " ", "Theme")]
    [InlineData("Battle [HQ] | Extended", "[HQ]", "Battle | Extended")]
    public void ATextLeavesTheTitlesAsWholeWords(string title, string text, string left) => Assert.Equal(left, MusicStore.WithoutText(title, text));

    private Task<ArtworkSearchResult> Search(ArtworkQuery query, ArtworkRequest request)
    {
        _searches++;
        return Task.FromResult(new ArtworkSearchResult([Candidate("launchbox", query.Title, request.Kind == ResourceKind.FrontCover ? 0 : 1)],
            [new("launchbox", ProviderOutcomeKind.Found, 1)]));
    }

    private static ArtworkCandidate Candidate(string provider, string title, float shape) =>
        new(provider, title, new Uri("https://example.test/t.png"), new Uri("https://example.test/i.png"), 0, 0, "", null) { Shape = shape };

    private static ProfileSettings Settings(ResourceDownloadMode mode) => new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid)
    {
        Resources = new ResourcePreferences(ResourcePreferences.Bit(ResourceKind.FrontCover) | ResourcePreferences.Bit(ResourceKind.Logo), mode)
    };

    private (LauncherDatabase Database, long Profile, long Game) Setup(ResourceDownloadMode mode)
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", Settings(mode));
        string file = Path.Combine(_temp.FullName, "game.iso");
        File.WriteAllText(file, "game");
        database.Library.Import(new GameImport(GameSource.Rom, file, "PlayStation 2", Title: "Shadow Hearts"));
        return (database, profile, database.Library.ListAll(profile).Single().Id);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _temp.Delete(true);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 24, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
