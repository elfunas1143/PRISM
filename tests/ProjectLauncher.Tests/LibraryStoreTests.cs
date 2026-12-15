using Microsoft.Data.Sqlite;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class LibraryStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("launcher-library-test-");
    private string Database => Path.Combine(_directory.FullName, "launcher.sqlite");

    [Fact]
    public void StartupRetirementRemovesLocalArtworkButKeepsHistoryAndIdentity()
    {
        var database = new LauncherDatabase(Database);
        long profile = database.Profiles.CreateAndActivate("Test", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        string path = Fixture("Missing.exe");
        var input = new GameImport(GameSource.Windows, path, "Windows");
        database.Library.Import(input);
        long game = Assert.Single(database.Library.ListAll(profile)).Id;
        database.Resources.Import(game, ResourceKind.FrontCover, Fixture("Cover.png"));
        var now = DateTimeOffset.UtcNow;
        long session = database.Sessions.Begin(profile, game, now);
        database.Sessions.Observe(session, new(now, now.AddMinutes(4)));
        database.Sessions.Close(session);
        File.Delete(path);

        Assert.Equal(1, database.Library.RetireMissingLocalGames());
        Assert.Empty(database.Library.ListAll(profile));
        Assert.Empty(database.Resources.List(game));
        Assert.Equal(0, database.Resources.Usage().UniqueFiles);
        Assert.Equal(TimeSpan.FromMinutes(4), Assert.Single(database.Sessions.History(profile)).Duration);
        Assert.Equal(TimeSpan.FromMinutes(4), Assert.Single(database.Sessions.ByPlatform(profile)).Observed);
        Assert.Equal(0, database.Library.RetireMissingLocalGames());
        Fixture("Missing.exe");
        Assert.Equal(1, database.Library.Import(input).Added);
        Assert.Equal(game, Assert.Single(database.Library.ListAll(profile)).Id);
    }

    [Fact]
    public void ExistingProfilesSurviveSchemaUpgradeAndSeeSharedLibrary()
    {
        using (var oldDatabase = new SqliteConnection($"Data Source={Database};Pooling=False"))
        {
            oldDatabase.Open();
            using var command = oldDatabase.CreateCommand();
            command.CommandText = """
                CREATE TABLE profiles (id INTEGER PRIMARY KEY, name TEXT NOT NULL, language INTEGER NOT NULL,
                    interfaces INTEGER NOT NULL, startup INTEGER NOT NULL);
                CREATE TABLE app_state (id INTEGER PRIMARY KEY, active_profile INTEGER NOT NULL REFERENCES profiles(id));
                INSERT INTO profiles VALUES (1, 'Ana', 1, 1, 1), (2, 'Lee', 2, 4, 4);
                INSERT INTO app_state VALUES (1, 1);
                PRAGMA user_version=1;
                """;
            command.ExecuteNonQuery();
        }

        var database = new LauncherDatabase(Database);
        Assert.Equal("Ana", database.Profiles.GetActiveProfile()?.Name);
        database.Library.Import(new GameImport(GameSource.Windows, Fixture("Game.exe"), ""));
        database.Profiles.Activate(2);
        var reopened = new LauncherDatabase(Database);
        Assert.Equal("Lee", reopened.Profiles.GetActiveProfile()?.Name);
        Assert.Single(reopened.Library.ListPage().Entries);
    }

    [Fact]
    public void PersonalDetailsAreIsolatedByProfileAndEditionAndSurviveBackup()
    {
        var database = new LauncherDatabase(Database);
        var settings = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid);
        long ana = database.Profiles.CreateAndActivate("Ana", settings);
        long lee = database.Profiles.CreateAndActivate("Lee", settings);
        var library = database.Library;
        var game = new GameImport(GameSource.Cloud, "https://example.test/game", "Cloud", Title: "Shared game");
        library.Import(game);
        library.Import(game with { Edition = "Deluxe" });
        long original = library.ListPage().Entries.Single(entry => entry.Edition == "").Id;
        long deluxe = library.ListPage().Entries.Single(entry => entry.Edition == "Deluxe").Id;
        var anas = new PersonalGameDetails(true, 4, GameStatus.Completed);
        var lees = new PersonalGameDetails(false, 2, GameStatus.Playing);
        library.SavePersonalDetails(ana, original, anas);
        library.SavePersonalDetails(lee, original, lees);
        Assert.Throws<ArgumentException>(() => library.SavePersonalDetails(ana, original, anas with { Rating = 0 }));
        Assert.Throws<SqliteException>(() => library.SavePersonalDetails(long.MaxValue, original, anas));
        Assert.Equal(anas, library.GetPersonalDetails(ana, original));
        Assert.Equal(new PersonalGameDetails(), library.GetPersonalDetails(ana, deluxe));
        Assert.Equal(original, Assert.Single(library.ListPage("shared", source: GameSource.Cloud, profileId: ana, favoriteOnly: true).Entries).Id);
        Assert.Empty(library.ListPage(profileId: lee, favoriteOnly: true).Entries);
        Assert.Equal(deluxe, Assert.Single(library.ListPage(profileId: ana, status: GameStatus.Pending).Entries).Id);
        Assert.Equal(lees, Assert.Single(library.ListPage(profileId: lee, status: GameStatus.Playing).Entries).Personal);
        Assert.Empty(library.ListPage(profileId: lee, status: GameStatus.Completed).Entries);

        string backup = Path.Combine(_directory.FullName, "library.plbackup");
        database.Backups.Export(backup);
        database.Backups.Reset();
        Assert.Equal(new PersonalGameDetails(), library.GetPersonalDetails(ana, original));
        database.Backups.Restore(backup);
        Assert.Equal(anas, library.GetPersonalDetails(ana, original));
        Assert.Equal(lees, library.GetPersonalDetails(lee, original));
        library.SavePersonalDetails(ana, original, new());
        Assert.Empty(library.ListPage(profileId: ana, favoriteOnly: true).Entries);
        Assert.Equal(lees, library.GetPersonalDetails(lee, original));
    }

    [Fact]
    public void ReimportKeepsManualTitleAndDistinctEditionsAndShortcuts()
    {
        string exe = Fixture("Game.EXE");
        string shortcut = Fixture("Game.lnk");
        var library = new LauncherDatabase(Database).Library;
        var input = new GameImport(GameSource.Windows, exe, "");
        Assert.Equal(new ImportResult(1, 0), library.Import(input));
        var entry = Assert.Single(library.ListPage().Entries);
        library.UpdateTitle(entry.Id, "Árbol");
        string samePath = OperatingSystem.IsWindows() ? exe.ToLowerInvariant() : exe;
        Assert.Equal(new ImportResult(0, 1), library.Import(input with { Location = samePath }));
        Assert.Equal("Árbol", Assert.Single(library.ListPage("árb").Entries).Title);
        library.Import(input with { Edition = "Colección" });
        library.Import(input with { Location = shortcut });
        Assert.Equal(3, library.ListPage().Entries.Count);
        File.Delete(exe);
        var reopened = new LauncherDatabase(Database).Library;
        Assert.Equal(GameAvailability.MissingFile, Assert.Single(reopened.ListPage("árb").Entries).Availability);
        Assert.Equal(3, reopened.ListPage().Entries.Count);
    }

    [Fact]
    public void RomFolderUsesExplicitExtensionFilterAndOptionalSubfolders()
    {
        Fixture("game.NES");
        Fixture("skip.txt");
        Fixture("sub/follow.iso");
        var library = new LauncherDatabase(Database).Library;
        string folder = _directory.FullName;
        Assert.Equal(new ImportResult(1, 0), library.ScanRomFolder(folder, "NES", ".nes, iso", false));
        Assert.Equal(new ImportResult(1, 1), library.ScanRomFolder(folder, "NES", ".nes, iso", true));
        Assert.Equal(GameAvailability.LocalFile, Assert.Single(library.ListPage("follow").Entries).Availability);
        Assert.All(library.ListPage().Entries, game => Assert.Equal("NES", game.Platform));
        Assert.Throws<ArgumentException>(() => library.ScanRomFolder(folder, "NES", "*.*", true));
    }

    [Fact]
    public void RomFolderOfAKnownConsoleSearchesItsOwnFiles()
    {
        Fixture("Crash (USA).cue");
        Fixture("Crash (USA).bin");
        Fixture("Spyro/Spyro (USA).CHD");
        Fixture("notes.iso");
        Fixture("ps3/BLUS30001/PS3_GAME/USRDIR/EBOOT.BIN");
        Fixture("ps3/BLUS30001/PS3_GAME/PARAM.SFO");
        var library = new LauncherDatabase(Database).Library;
        string folder = _directory.FullName;
        var ps1 = RomPlatforms.Find("playstation")!;
        Assert.Equal(new ImportResult(2, 0), library.ScanRomFolder(folder, ps1, true));
        Assert.Equal(["Crash (USA)", "Spyro (USA)"], library.ListPage().Entries.Select(game => game.Title).Order().ToArray());
        Assert.All(library.ListPage().Entries, game => Assert.Equal("PlayStation", game.Platform));
        Assert.Equal(new ImportResult(1, 0), library.ScanRomFolder(Path.Combine(folder, "ps3"), RomPlatforms.Find("PlayStation 3")!, true));
        Assert.Equal("PlayStation 3", Assert.Single(library.ListPage("BLUS30001").Entries).Platform);
    }

    [Fact]
    public void CloudValidatesLinksAndKeepsSavedStatusWithoutConnection()
    {
        var library = new LauncherDatabase(Database).Library;
        var link = new GameImport(GameSource.Cloud, "HTTPS://EXAMPLE.COM:443/games/sample", "Cloud");
        Assert.Equal(new ImportResult(1, 0), library.Import(link));
        Assert.Equal(new ImportResult(0, 1), library.Import(link with { Location = "https://example.com/games/sample" }));
        Assert.Throws<ArgumentException>(() => library.Import(link with { Location = "file:///C:/fake.txt" }));
        Assert.Throws<ArgumentException>(() => library.Import(link with { Location = "https://user:password@example.com/" }));
        Assert.Equal(GameAvailability.SavedLink, Assert.Single(library.ListPage().Entries).Availability);
        Assert.Throws<ArgumentException>(() => library.Import(new GameImport(GameSource.Windows, Fixture("not-a-game.txt"), "")));
    }

    [Fact]
    public void RemovingAGameTakesItsLibraryDataButNotTheOtherGames()
    {
        var database = new LauncherDatabase(Database);
        long profile = database.Profiles.CreateAndActivate("P", new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        database.Library.ImportMany([new GameImport(GameSource.Cloud, "https://example.test/a", "PC", Title: "A"),
            new GameImport(GameSource.Cloud, "https://example.test/b", "PC", Title: "B")]);
        var games = database.Library.ListAll(profile);
        long removed = games.Single(game => game.Title == "A").Id;
        database.Library.SavePersonalDetails(profile, removed, new PersonalGameDetails(Favorite: true));

        database.Library.Remove(removed);

        Assert.Equal(["B"], database.Library.ListAll(profile).Select(game => game.Title));
        Assert.Equal(new PersonalGameDetails(), database.Library.GetPersonalDetails(profile, removed));
        Assert.Throws<KeyNotFoundException>(() => database.Library.Remove(removed));
    }

    [Fact]
    public void PaginationAndTitleSearchHaveStableResults()
    {
        var library = new LauncherDatabase(Database).Library;
        for (int id = 0; id < LibraryStore.PageSize + 1; id++)
            library.Import(new GameImport(GameSource.Cloud, $"https://example.com/{id}", "Cloud", Title: "Same title"));

        var first = library.ListPage();
        var second = library.ListPage(page: 1);
        Assert.True(first.HasMore);
        Assert.False(second.HasMore);
        Assert.DoesNotContain(first.Entries, game => game.Id == Assert.Single(second.Entries).Id);
        Assert.Empty(library.ListPage("absent").Entries);
        library.Import(new GameImport(GameSource.Cloud, "https://example.com/another", "Other"));
        Assert.Equal(first.Entries.Concat(second.Entries), library.ListByPlatform(" cloud "));
        Assert.Equal(new[] { ("Cloud", LibraryStore.PageSize + 1), ("Other", 1) }, library.CountByPlatform());
        Assert.Empty(library.ListByPlatform("absent"));
    }

    private string Fixture(string relativePath)
    {
        string path = Path.Combine(_directory.FullName, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "Synthetic library import fixture");
        return path;
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
