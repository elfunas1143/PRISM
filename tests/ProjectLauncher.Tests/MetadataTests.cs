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
                        "P178":[{"mainsnak":{"datavalue":{"value":{"id":"Q4"}}}}],
                        "P179":[{"mainsnak":{"datavalue":{"value":{"id":"Q13"}}}}],
                        "P1872":[{"mainsnak":{"datavalue":{"value":{"amount":"+1"}}}}],
                        "P1873":[{"mainsnak":{"datavalue":{"value":{"amount":"+4"}}}}],
                        "P404":[{"mainsnak":{"datavalue":{"value":{"id":"Q14"}}}}],
                        "P908":[{"mainsnak":{"datavalue":{"value":{"id":"Q15"}}}}],
                        "P437":[{"mainsnak":{"datavalue":{"value":{"id":"Q16"}}}}],
                        "P1733":[{"mainsnak":{"datavalue":{"value":"456"}}}],
                        "P2864":[{"mainsnak":{"datavalue":{"value":"1234"}}}],
                        "P444":[
                          {"mainsnak":{"datavalue":{"value":"89/100"}},"qualifiers":{"P459":[{"datavalue":{"value":{"id":"Q114712322"}}}]}},
                          {"mainsnak":{"datavalue":{"value":"89%"}},"qualifiers":{"P459":[{"datavalue":{"value":{"id":"Q119576498"}}}]}},
                          {"mainsnak":{"datavalue":{"value":"91/100"}},"qualifiers":{"P400":[{"datavalue":{"value":{"id":"Q17"}}}]}},
                          {"mainsnak":{"datavalue":{"value":"91/100"}},"qualifiers":{"P400":[{"datavalue":{"value":{"id":"Q17"}}}]}},
                          {"rank":"deprecated","mainsnak":{"datavalue":{"value":"0/100"}}},
                          {"mainsnak":{"datavalue":{"value":"20/100"}},"qualifiers":{"P518":[{"datavalue":{"value":{"id":"Q18"}}}]}}
                        ]
                      }}}}
                    """,
                "/wiki/Special:EntityData/Q99.json" => """
                    {"entities":{"Q99":{"claims":{"P31":[{"mainsnak":{"datavalue":{"value":{"id":"Q5"}}}}]}}}}
                    """,
                "/w/rest.php/wikibase/v1/entities/items/Q4/labels" => """
                    {"es":"Equipo","en":"Team"}
                    """,
                "/w/rest.php/wikibase/v1/entities/items/Q13/labels" => """{"es":"Saga de prueba"}""",
                "/w/rest.php/wikibase/v1/entities/items/Q14/labels" => """{"es":"Cooperativo"}""",
                "/w/rest.php/wikibase/v1/entities/items/Q15/labels" => """{"en":"PEGI 12"}""",
                "/w/rest.php/wikibase/v1/entities/items/Q16/labels" => """{"es":"Descarga digital"}""",
                "/w/rest.php/wikibase/v1/entities/items/Q17/labels" => """{"en":"Nintendo Switch"}""",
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
        Assert.Equal("2007-03-11", result.Details.ReleaseDate);
        Assert.Equal("Saga de prueba", result.Details.Franchise);
        Assert.Equal("1–4", result.Details.Players);
        Assert.Equal("Cooperativo", result.Details.GameModes);
        Assert.Equal("PEGI 12", result.Details.AgeRatings);
        Assert.Equal("Descarga digital", result.Details.DistributionFormat);
        Assert.Equal("Steam 456, OpenCritic 1234", result.Details.CatalogIds);
        Assert.Equal("89/100 (promedio de la crítica) · 89% (recomendación de la crítica) · 91/100 (Nintendo Switch)",
            result.Details.ExternalRatings);
    }

    [Fact]
    public async Task ExternalRatingsStayWithSharedMetadataAndManualClearsSurviveASecondMatch()
    {
        var database = new LauncherDatabase(PathTo("scores.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Perfil", Settings);
        long game = Import(database, "Original");
        database.Library.SavePersonalDetails(profile, game, new PersonalGameDetails(Rating: 3));
        var candidate = Candidate with { Details = Candidate.Details with { ExternalRatings = "91/100", CatalogIds = "Steam 456" } };
        database.Metadata.Request(game, "Juego", LauncherLanguage.Spanish);
        await database.Metadata.RunNextAsync(Results(candidate));
        Assert.Equal("", database.Metadata.GetDetails(game).ExternalRatings);
        Assert.True(database.Metadata.Accept(game, database.Metadata.Review(game)!.Revision, candidate.SourceId));
        Assert.Equal("91/100", database.Metadata.GetDetails(game).ExternalRatings);

        string backup = PathTo("scores.plbackup");
        database.Backups.Export(backup);
        var restored = new LauncherDatabase(PathTo("restored-scores.sqlite"));
        restored.Backups.Restore(backup);
        Assert.Equal("91/100", restored.Metadata.GetDetails(game).ExternalRatings);
        Assert.Equal(3, restored.Library.GetPersonalDetails(profile, game).Rating);
        restored.Metadata.EditBatch([game], MetadataField.ExternalRatings, "");
        restored.Metadata.Request(game, "Juego", LauncherLanguage.Spanish);
        await restored.Metadata.RunNextAsync(Results(candidate));
        Assert.True(restored.Metadata.Accept(game, restored.Metadata.Review(game)!.Revision, candidate.SourceId));
        Assert.Equal("", restored.Metadata.GetDetails(game).ExternalRatings);
        Assert.Equal("Steam 456", restored.Metadata.GetDetails(game).CatalogIds);
        Assert.Equal(3, restored.Library.GetPersonalDetails(profile, game).Rating);
    }

    [Fact]
    public async Task WikidataKeepsKnownFieldsAndPausesAfterALabelRequestIsThrottled()
    {
        int requests = 0;
        using var http = new HttpClient(new RoutingHandler(_ => """
            {"entities":{"Q12":{"labels":{"es":{"value":"Juego"}},"claims":{
              "P31":[{"mainsnak":{"datavalue":{"value":{"id":"Q7889"}}}}],
              "P577":[{"mainsnak":{"datavalue":{"value":{"time":"+2007-03-11T00:00:00Z","precision":11}}}}],
              "P404":[{"mainsnak":{"datavalue":{"value":{"id":"Q14"}}}}]
            }}}}
            """, request =>
            {
                requests++;
                return request.RequestUri!.AbsolutePath.EndsWith("/labels", StringComparison.Ordinal);
            }));
        var provider = new WikidataGameProvider(http);
        var lookup = new MetadataLookup("Q12", LauncherLanguage.Spanish);
        var partial = Assert.Single(await provider.FindAsync(lookup, CancellationToken.None));
        Assert.Equal("2007-03-11", partial.Details.ReleaseDate);
        Assert.Equal("", partial.Details.GameModes);
        await Assert.ThrowsAsync<MetadataThrottledException>(() => provider.FindAsync(lookup, CancellationToken.None));
        Assert.Equal(2, requests);
    }

    [Fact]
    public async Task ExpandedDetailsReadLegacyJsonAndPreserveAnExplicitClearThroughApprovalAndBackup()
    {
        string path = PathTo("data.sqlite");
        var database = new LauncherDatabase(path);
        database.Profiles.CreateAndActivate("Perfil", Settings);
        long id = Import(database, "Legacy");
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False"))
        {
            connection.Open();
            using (var legacy = connection.CreateCommand())
            {
                legacy.CommandText = """
                    ALTER TABLE profiles DROP COLUMN spiral_tutorial;
                    DROP TABLE spiral_preferences;
                    ALTER TABLE profiles DROP COLUMN interface_all;
                    ALTER TABLE profiles DROP COLUMN interface_first;
                    ALTER TABLE profiles DROP COLUMN wii_tutorial;
                    DROP TABLE wii_preferences;
                    DROP TABLE wii_channels;
                    DROP TABLE wii_notes;
                    ALTER TABLE profiles DROP COLUMN interface_set;
                    ALTER TABLE profiles DROP COLUMN interface_startup;
                    ALTER TABLE profiles DROP COLUMN panel_tutorial;
                    DROP TABLE panel_preferences;
                    DROP TABLE graphics_preferences;
                    DROP TABLE sound_preferences;
                    ALTER TABLE profiles DROP COLUMN avatar_image;
                    ALTER TABLE profiles DROP COLUMN avatar_preset;
                    DROP TABLE game_display_platforms;
                    DROP TABLE game_artwork_locks;
                    ALTER TABLE game_media DROP COLUMN source_provider;
                    ALTER TABLE game_media DROP COLUMN source_image;
                    ALTER TABLE game_media DROP COLUMN source_label;
                    DROP TABLE artwork_providers;
                    DROP TABLE control_shortcuts;
                    DROP TABLE package_choices;
                    DROP TABLE community_packages;
                    DROP TABLE external_apps;
                    DROP TABLE windows_preferences;
                    DROP TABLE video_preferences;
                    DROP TABLE game_videos;
                    DROP TABLE game_soundtracks;
                    DROP TABLE music_plays;
                    DROP TABLE music_playlist_tracks;
                    DROP TABLE music_playlists;
                    DROP TABLE music_favorite_tracks;
                    DROP TABLE music_favorite_albums;
                    DROP TABLE music_tracks;
                    DROP TABLE music_albums;
                    DROP TABLE music_preferences;
                    DROP TABLE xmb_game_representations;
                    DROP TABLE xmb_preferences;
                    DROP TABLE shelf_logos;
                    DROP TABLE shelf_decorations;
                    DROP TABLE shelf_game_positions;
                    DROP TABLE shelf_rows;
                    DROP TABLE user_collection_games;
                    DROP TABLE user_collections;
                    DROP TABLE shelf_preferences;
                    DROP TABLE manual_positions;
                    DROP TABLE game_physical_dimensions;
                    DROP TABLE game_physical_formats;
                    DROP TABLE grid_game_icons;
                    DROP TABLE grid_folder_games;
                    DROP TABLE grid_cells;
                    DROP TABLE grid_folders;
                    DROP TABLE grid_widgets;
                    DROP TABLE grid_preferences;
                    DROP TABLE game_emulator_arguments;
                    DROP TABLE game_emulator_choice;
                    DROP TABLE emulator_platforms;
                    DROP TABLE emulators;
                    DROP TABLE game_sessions;
                    DROP TABLE resource_storage_settings;
                    DROP TABLE artwork_region_overrides;
                    DROP TABLE artwork_preferences;
                    ALTER TABLE game_media DROP COLUMN commons_page;
                    ALTER TABLE resource_downloads DROP COLUMN commons_page;
                    ALTER TABLE resource_downloads DROP COLUMN commons_sha1;
                    DROP TABLE epic_installations;
                    DROP TABLE epic_scan_settings;
                    DROP TABLE profile_game_preferences;
                    DROP TABLE game_metadata;
                    CREATE TABLE game_metadata (
                        game_id INTEGER PRIMARY KEY REFERENCES games(id) ON DELETE CASCADE,
                        details TEXT NOT NULL,
                        manual_fields INTEGER NOT NULL CHECK(manual_fields BETWEEN 0 AND 127),
                        match_source TEXT
                    );
                    PRAGMA user_version=11;
                    """;
                legacy.ExecuteNonQuery();
            }
            using var command = connection.CreateCommand();
            command.CommandText = "INSERT INTO game_metadata(game_id,details,manual_fields) VALUES($id,$json,2);";
            command.Parameters.AddWithValue("$id", id);
            command.Parameters.AddWithValue("$json", """{"OriginalTitle":"","Description":"Original","ReleaseYear":"","Developer":"","Publisher":"","Genre":"","Platforms":""}""");
            command.ExecuteNonQuery();
        }
        database = new LauncherDatabase(path);

        Assert.Equal("", database.Metadata.GetDetails(id).Franchise);
        Assert.Throws<ArgumentException>(() => database.Metadata.EditBatch([id], MetadataField.ReleaseDate, "2021-02-29"));
        Assert.Throws<ArgumentException>(() => database.Metadata.EditBatch([id], MetadataField.DiscCount, "0"));
        database.Metadata.SaveDetails(id, database.Metadata.GetDetails(id) with { DiscCount = "2", RequiredStorage = "8 GiB" });
        database.Metadata.EditBatch([id], MetadataField.Franchise, "");
        database.Metadata.Request(id, "Legacy", LauncherLanguage.Spanish);
        await database.Metadata.RunNextAsync(Results(Candidate with
        {
            Details = Candidate.Details with { Franchise = "Saga", ReleaseDate = "2007-03-11", DiscCount = "5", GameModes = "Cooperativo" }
        }));
        Assert.True(database.Metadata.Accept(id, database.Metadata.Review(id)!.Revision, Candidate.SourceId));
        string backup = PathTo("metadata.plbackup");
        database.Backups.Export(backup);
        var restored = new LauncherDatabase(PathTo("restored.sqlite"));
        restored.Backups.Restore(backup);
        Assert.Equal(database.Metadata.GetDetails(id), restored.Metadata.GetDetails(id));
        Assert.True(restored.Metadata.GetDetails(id) is
            { Description: "Original", Franchise: "", ReleaseDate: "2007-03-11", DiscCount: "2", RequiredStorage: "8 GiB", GameModes: "Cooperativo" });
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

    private sealed class RoutingHandler(Func<HttpRequestMessage, string> body, Func<HttpRequestMessage, bool>? throttled = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(throttled?.Invoke(request) == true ? new HttpResponseMessage(HttpStatusCode.TooManyRequests) : new HttpResponseMessage(HttpStatusCode.OK)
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
