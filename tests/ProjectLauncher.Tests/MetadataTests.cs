using System.Net;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class MetadataTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-metadata-test-");
    private string PathTo(string file) => Path.Combine(_temp.FullName, file);
    private static readonly ProfileSettings Settings = new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid);
    private static readonly MetadataCandidate Candidate = new("wikidata:Q12", "Juego",
        new GameDetails("Original", "Descripción externa", "2007", "Equipo", Genre: "Aventura"));

    [Fact]
    public async Task AutomaticSearchWaitsForApprovalAndPreservesManualFieldsAndTitle()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings, MetadataMode.Automatic);
        long game = Import(database, "Título importado");
        database.Library.UpdateTitle(game, "Título editado");
        database.Metadata.SaveDetails(game, new(Description: "Descripción propia"));

        var reopened = new LauncherDatabase(PathTo("data.sqlite"));
        var provider = new FixtureProvider((query, _) =>
        {
            Assert.Equal(new MetadataLookup("Título importado", LauncherLanguage.Spanish), query);
            return Task.FromResult<IReadOnlyList<MetadataCandidate>>([Candidate]);
        });
        Assert.Equal(MetadataState.Waiting, reopened.Metadata.Review(game)?.State);
        await reopened.Metadata.RunNextAsync(provider);
        Assert.Equal("", reopened.Metadata.GetDetails(game).ReleaseYear);
        MetadataReview review = Assert.IsType<MetadataReview>(reopened.Metadata.Review(game));
        Assert.Equal(MetadataState.Ready, review.State);
        Assert.False(reopened.Metadata.Accept(game, "stale", Candidate.SourceId));
        Assert.True(reopened.Metadata.Accept(game, review.Revision, Candidate.SourceId));
        Assert.Equal("Título editado", Assert.Single(reopened.Library.ListPage().Entries).Title);
        Assert.Equal("Descripción propia", reopened.Metadata.GetDetails(game).Description);
        Assert.Equal("2007", reopened.Metadata.GetDetails(game).ReleaseYear);
        Assert.Equal(MetadataState.Approved, reopened.Metadata.Review(game)?.State);

        reopened.Metadata.SaveDetails(game, reopened.Metadata.GetDetails(game) with { ReleaseYear = "" });
        reopened.Metadata.Request(game, "Original", LauncherLanguage.English);
        await reopened.Metadata.RunNextAsync(Results(Candidate));
        Assert.True(reopened.Metadata.Accept(game, reopened.Metadata.Review(game)!.Revision, Candidate.SourceId));
        Assert.Equal("", reopened.Metadata.GetDetails(game).ReleaseYear);
        reopened.Metadata.Request(game, "Original", LauncherLanguage.English);
        await reopened.Metadata.RunNextAsync(Results(Candidate));
        var backup = PathTo("metadata.plbackup");
        reopened.Backups.Export(backup);
        reopened.Backups.Reset();
        reopened.Backups.Restore(backup);
        Assert.Equal(MetadataMode.Automatic, reopened.Metadata.Mode);
        Assert.Null(reopened.Metadata.Review(game));
        Assert.Equal("Descripción propia", reopened.Metadata.GetDetails(game).Description);
        Assert.Equal("Aventura", reopened.Metadata.GetDetails(game).Genre);
    }

    [Fact]
    public async Task ALocalOnlyLookupFindsAnotherEditionWithoutUsingTheNetwork()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings, metadataPreferences:
            new MetadataPreferences(MetadataMode.OnRequest, MetadataSources.LocalLibrary));
        long source = Import(database, "Café");
        database.Metadata.SaveDetails(source, new(ReleaseYear: "2001", Developer: "Equipo local"));
        database.Metadata.Mode = MetadataMode.Automatic;
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/edition", "Second platform", "Deluxe", "CAFÉ"));
        long target = database.Library.ListPage("café").Entries.Single(game => game.Id != source).Id;
        var reopened = new LauncherDatabase(PathTo("data.sqlite"));
        var remote = new FixtureProvider((_, _) => throw new InvalidOperationException("Unexpected network access."));
        await reopened.Metadata.RunNextAsync(remote);
        Assert.Equal(0, remote.Calls);
        var review = reopened.Metadata.Review(target)!;
        var candidate = Assert.Single(review.Candidates);
        Assert.Equal($"library:{source}", candidate.SourceId);
        Assert.Equal("", reopened.Metadata.GetDetails(target).ReleaseYear);
        Assert.True(reopened.Metadata.Accept(target, review.Revision, candidate.SourceId));
        Assert.Equal("2001", reopened.Metadata.GetDetails(target).ReleaseYear);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PriorityChangesSuggestionOrderAndEachApprovalOnlyFillsMissingFields(bool preferLocal)
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings);
        database.Metadata.Preferences = new MetadataPreferences(MetadataMode.OnRequest, MetadataSources.All, preferLocal);
        long source = Import(database, "Juego");
        database.Metadata.SaveDetails(source, new(Description: "Ficha local", ReleaseYear: "2001"));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/alternate", "Other", Title: "Juego"));
        long target = database.Library.ListPage("Juego").Entries.Single(game => game.Id != source).Id;
        database.Metadata.Request(target, "Juego", LauncherLanguage.Spanish);
        await database.Metadata.RunNextAsync(Results(Candidate));

        var review = database.Metadata.Review(target)!;
        Assert.Equal(2, review.Candidates.Count);
        string expected = preferLocal ? $"library:{source}" : Candidate.SourceId;
        Assert.Equal(expected, review.Candidates[0].SourceId);
        Assert.True(database.Metadata.Accept(target, review.Revision, expected));
        var rest = database.Metadata.Review(target)!;
        Assert.NotEqual(review.Revision, rest.Revision);
        Assert.False(database.Metadata.Accept(target, review.Revision, rest.Candidates.Single().SourceId));
        Assert.True(database.Metadata.Accept(target, rest.Revision, rest.Candidates.Single().SourceId));
        Assert.Equal(preferLocal ? "2001" : "2007", database.Metadata.GetDetails(target).ReleaseYear);
        Assert.Equal("Equipo", database.Metadata.GetDetails(target).Developer);
        Assert.Equal(MetadataState.Approved, database.Metadata.Review(target)?.State);
    }

    [Fact]
    public async Task LocalCandidatesRemainAvailableWhenWikidataCannotConnect()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings);
        database.Metadata.Preferences = new MetadataPreferences(MetadataMode.OnRequest, MetadataSources.All, PreferLocal: false);
        long source = Import(database, "Juego");
        database.Metadata.SaveDetails(source, new(ReleaseYear: "2010"));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/variant", "Console", Title: "Juego"));
        long target = database.Library.ListPage("Juego").Entries.Single(game => game.Id != source).Id;
        database.Metadata.Request(target, "Juego", LauncherLanguage.Spanish);
        await database.Metadata.RunNextAsync(new FixtureProvider((_, _) => throw new HttpRequestException("Offline")));
        var review = database.Metadata.Review(target)!;
        Assert.Equal(MetadataState.Ready, review.State);
        Assert.Equal($"library:{source}", Assert.Single(review.Candidates).SourceId);
    }

    [Fact]
    public async Task InstalledProfilesDefaultToOnRequestAndDisabledModeDoesNotSearch()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings);
        long game = Import(database, "Local");
        Assert.Equal(MetadataMode.OnRequest, database.Metadata.Mode);
        Assert.Null(database.Metadata.Review(game));
        database.Metadata.Request(game, "Manual", LauncherLanguage.English);
        database.Metadata.Mode = MetadataMode.Disabled;
        var provider = Results(Candidate);
        await database.Metadata.RunNextAsync(provider);
        Assert.Equal(0, provider.Calls);
        Assert.Throws<InvalidOperationException>(() => database.Metadata.Request(game, "Manual", LauncherLanguage.English));
        database.Metadata.Mode = MetadataMode.OnRequest;
        await database.Metadata.RunNextAsync(provider);
        Assert.Equal(1, provider.Calls);
        database.Metadata.Dismiss(game, database.Metadata.Review(game)!.Revision);
        Assert.Equal(MetadataState.Dismissed, database.Metadata.Review(game)?.State);
    }

    [Fact]
    public async Task AProviderDelayGatesNewRequestsAndSearchesContinueLater()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings, MetadataMode.Automatic);
        long first = Import(database, "Primero");
        var clock = new TestClock();
        var busy = new FixtureProvider((_, _) => throw new MetadataThrottledException(TimeSpan.FromSeconds(90)));
        await database.Metadata.RunNextAsync(busy, clock);
        Assert.Equal(MetadataState.Waiting, database.Metadata.Review(first)?.State);
        long newGame = Import(database, "Nuevo");
        database.Metadata.Request(newGame, "Nuevo", LauncherLanguage.Spanish);
        var available = Results(Candidate);
        clock.Utc += TimeSpan.FromSeconds(61);
        await database.Metadata.RunNextAsync(available, clock);
        Assert.Equal(0, available.Calls);
        clock.Utc += TimeSpan.FromSeconds(31);
        await database.Metadata.RunNextAsync(available, clock);
        Assert.Equal(1, available.Calls);
        Assert.Equal(MetadataState.Ready, database.Metadata.Review(newGame)?.State);
    }

    [Fact]
    public async Task NewSearchReplacesAnInFlightRequestWithoutApplyingItsResults()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings, MetadataMode.Automatic);
        long game = Import(database, "Primero");
        var waiting = new TaskCompletionSource<IReadOnlyList<MetadataCandidate>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var provider = new FixtureProvider((_, _) => waiting.Task);
        var run = database.Metadata.RunNextAsync(provider);
        Assert.Equal(1, provider.Calls);
        database.Metadata.Request(game, "Nueva búsqueda", LauncherLanguage.English);
        var revision = database.Metadata.Review(game)!.Revision;
        waiting.SetResult([Candidate]);
        await run;
        Assert.Equal(revision, database.Metadata.Review(game)?.Revision);
        Assert.Equal(MetadataState.Waiting, database.Metadata.Review(game)?.State);
        Assert.Equal("", database.Metadata.GetDetails(game).Genre);
    }

    [Fact]
    public async Task WikidataUsesLocalizedLabelsVideoGameTypeAndHumanReadableClaimValues()
    {
        using var http = new HttpClient(new RoutingHandler(request =>
        {
            Assert.Equal("es", request.Headers.AcceptLanguage.Single().Value);
            Assert.Contains("ProjectLauncher", request.Headers.UserAgent.ToString());
            string path = request.RequestUri!.AbsolutePath;
            return path switch
            {
                "/w/rest.php/v1/search/page" => """
                    {"pages":[{"key":"Q12"},{"key":"Q99"},{"key":"Q12"},{"key":"Special:Unexpected"}]}
                    """,
                "/wiki/Special:EntityData/Q12.json" => """
                    {"entities":{"Q12":{"labels":{"es":{"value":"Juego"},"en":{"value":"Game"}},
                      "descriptions":{"en":{"value":"Puzzle game"}},
                      "claims":{
                        "P31":[{"mainsnak":{"datavalue":{"value":{"id":"Q7889"}}}}],
                        "P1705":[{"mainsnak":{"datavalue":{"value":{"text":"Original"}}}}],
                        "P577":[{"rank":"deprecated","mainsnak":{"datavalue":{"value":{"time":"+1995-01-01T00:00:00Z","precision":11}}}},
                          {"rank":"preferred","mainsnak":{"datavalue":{"value":{"time":"+2007-03-11T00:00:00Z","precision":11}}}}],
                        "P178":[{"mainsnak":{"datavalue":{"value":{"id":"Q4"}}}}]
                      }}}}
                    """,
                "/wiki/Special:EntityData/Q99.json" => """
                    {"entities":{"Q99":{"claims":{"P31":[{"mainsnak":{"datavalue":{"value":{"id":"Q5"}}}}]}}}}
                    """,
                "/w/rest.php/wikibase/v1/entities/items/Q4/labels" => """
                    {"es":"Equipo","en":"Team"}
                    """,
                _ => throw new InvalidOperationException(path)
            };
        }));
        var result = Assert.Single(await new WikidataGameProvider(http).FindAsync(
            new MetadataLookup("Juego", LauncherLanguage.Spanish), CancellationToken.None));
        Assert.Equal("wikidata:Q12", result.SourceId);
        Assert.Equal("Juego", result.Label);
        Assert.Equal("Puzzle game", result.Details.Description);
        Assert.Equal("Original", result.Details.OriginalTitle);
        Assert.Equal("Equipo", result.Details.Developer);
        Assert.Equal("2007", result.Details.ReleaseYear);
    }

    private static long Import(LauncherDatabase database, string title)
    {
        database.Library.Import(new GameImport(GameSource.Cloud, $"https://example.test/{Guid.NewGuid():N}", "Cloud", Title: title));
        return Assert.Single(database.Library.ListPage(title).Entries).Id;
    }

    [Fact]
    public async Task BatchOnlyAppliesMarkedMatchesAndRollsBackOnStaleRevision()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings);
        long first = Import(database, "Primero");
        long second = Import(database, "Segundo");
        long unmarked = Import(database, "Tercero");
        long waiting = Import(database, "Esperando");
        database.Metadata.SaveDetails(first, new(Description: "Edición manual"));
        foreach (long id in new[] { first, second, unmarked })
        {
            database.Metadata.Request(id, "Juego", LauncherLanguage.Spanish);
            await database.Metadata.RunNextAsync(Results(Candidate));
        }
        database.Metadata.Request(waiting, "Pendiente", LauncherLanguage.Spanish);

        var pending = database.Metadata.ListPendingApprovals();
        Assert.Equal(new[] { first, second, unmarked }, pending.Games.Select(game => game.GameId));
        var a = new MetadataApproval(first, pending.Games[0].Review.Revision, Candidate.SourceId);
        var b = new MetadataApproval(second, pending.Games[1].Review.Revision, Candidate.SourceId);
        Assert.False(database.Metadata.AcceptBatch([a, b with { Revision = "superseded" }]));
        Assert.Equal("", database.Metadata.GetDetails(first).ReleaseYear);
        Assert.Throws<ArgumentException>(() => database.Metadata.AcceptBatch([a, a]));
        Assert.True(database.Metadata.AcceptBatch([a, b]));
        Assert.Equal("Edición manual", database.Metadata.GetDetails(first).Description);
        Assert.Equal("2007", database.Metadata.GetDetails(second).ReleaseYear);
        Assert.Equal("", database.Metadata.GetDetails(unmarked).ReleaseYear);
        Assert.Equal(unmarked, Assert.Single(database.Metadata.ListPendingApprovals().Games).GameId);
        Assert.False(database.Metadata.AcceptBatch([a, b]));
    }

    [Fact]
    public async Task ManualBatchChangesOnlyTheChosenFieldAndProtectsAnExplicitClear()
    {
        var database = new LauncherDatabase(PathTo("data.sqlite"));
        database.Profiles.CreateAndActivate("Perfil", Settings);
        long first = Import(database, "Primero");
        long second = Import(database, "Segundo");
        database.Metadata.SaveDetails(first, new(Description: "Primera ficha"));
        Assert.Throws<ArgumentException>(() => database.Metadata.EditBatch([first, second], MetadataField.ReleaseYear, "202"));
        Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => database.Metadata.EditBatch([first, long.MaxValue], MetadataField.Genre, "Acción"));
        Assert.Equal("", database.Metadata.GetDetails(first).Genre);

        database.Metadata.EditBatch([first, second], MetadataField.Genre, " Cooperativo ");
        Assert.Equal("Cooperativo", database.Metadata.GetDetails(first).Genre);
        Assert.Equal("Cooperativo", database.Metadata.GetDetails(second).Genre);
        Assert.Equal("Primera ficha", database.Metadata.GetDetails(first).Description);
        database.Metadata.EditBatch([first], MetadataField.Genre, "");
        database.Metadata.Request(first, "Juego", LauncherLanguage.Spanish);
        await database.Metadata.RunNextAsync(Results(Candidate));
        Assert.True(database.Metadata.Accept(first, database.Metadata.Review(first)!.Revision, Candidate.SourceId));
        Assert.Equal("", database.Metadata.GetDetails(first).Genre);
        Assert.Equal("2007", database.Metadata.GetDetails(first).ReleaseYear);
    }

    private static FixtureProvider Results(params MetadataCandidate[] candidates) =>
        new((_, _) => Task.FromResult<IReadOnlyList<MetadataCandidate>>(candidates));

    private sealed class FixtureProvider(Func<MetadataLookup, CancellationToken, Task<IReadOnlyList<MetadataCandidate>>> fixture)
        : IMetadataProvider
    {
        public int Calls { get; private set; }
        public Task<IReadOnlyList<MetadataCandidate>> FindAsync(MetadataLookup lookup, CancellationToken cancellation)
        {
            Calls++;
            return fixture(lookup, cancellation);
        }
    }

    private sealed class RoutingHandler(Func<HttpRequestMessage, string> body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body(request), System.Text.Encoding.UTF8, "application/json")
            });
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Utc { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Utc;
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
