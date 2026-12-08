using Microsoft.Data.Sqlite;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

/// <summary>R1: the persistent user-data folder of development builds and the safe migration into it.</summary>
public sealed class DataLocationTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-data-location-test-");
    private string Local(params string[] parts) => Path.Combine([_temp.FullName, .. parts]);

    private string Repository()
    {
        string root = Local("repo");
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, DataLocations.DevelopmentMarker), "");
        return root;
    }

    [Fact]
    public void EveryDevelopmentBuildSharesTheRepositoryUserData()
    {
        string root = Repository();
        // Two exported builds and the engine run from the editor tools all resolve to the same folder.
        var first = DataLocations.Resolve(Path.Combine(root, "build", "portable-aaaa", "ProjectLauncher.exe"), null);
        var second = DataLocations.Resolve(Path.Combine(root, "build", "portable-bbbb", "ProjectLauncher.exe"), null);
        var editor = DataLocations.Resolve(Path.Combine(root, ".tools", "godot", "Godot_v4", "Godot.exe"), null);
        foreach (var location in new[] { first, second, editor })
        {
            Assert.Equal(DataLocationKind.Development, location.Kind);
            Assert.Equal(Path.Combine(root, "user-data"), location.DataDirectory);
            Assert.Equal(Path.Combine(root, "backups"), location.BackupDirectory);
            Assert.Equal(root, location.DevelopmentRoot);
        }
        // The user data never lives inside build/, so cleaning the builds cannot reach it.
        Assert.False(first.DataDirectory.StartsWith(Path.Combine(root, "build"), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ADistributedPortableKeepsItsDataNextToTheProgram()
    {
        string folder = Local("Games", "Project Launcher");
        var location = DataLocations.Resolve(Path.Combine(folder, "ProjectLauncher.exe"), null);
        Assert.Equal(DataLocationKind.Program, location.Kind);
        Assert.Equal(Path.Combine(folder, "data"), location.DataDirectory);
        Assert.Equal(Path.Combine(folder, "backups"), location.BackupDirectory);
        Assert.Null(location.DevelopmentRoot);
    }

    [Fact]
    public void TheOverrideWinsSoTestsNeverTouchTheRealLibrary()
    {
        string root = Repository();
        string throwaway = Local("build", "controller-test-1234");
        var location = DataLocations.Resolve(Path.Combine(root, "build", "portable-aaaa", "ProjectLauncher.exe"), throwaway);
        Assert.Equal(DataLocationKind.Override, location.Kind);
        Assert.Equal(throwaway, location.DataDirectory);
        Assert.NotEqual(Path.Combine(root, "user-data"), location.DataDirectory);
        Assert.True(DataLocations.IsAutomatedRun(["--", "--controller-smoke"]));
        Assert.True(DataLocations.IsAutomatedRun(["--benchmark", "report.json"]));
        Assert.False(DataLocations.IsAutomatedRun(["--console"]));
    }

    [Fact]
    public void TheMarkerIsOnlyLookedForAFewFoldersUp()
    {
        string root = Repository();
        string deep = Path.Combine([root, .. Enumerable.Repeat("x", DataLocations.SearchDepth + 1)]);
        Assert.Equal(DataLocationKind.Program, DataLocations.Resolve(Path.Combine(deep, "ProjectLauncher.exe"), null).Kind);
    }

    [Fact]
    public void MigrationCopiesTheLibraryAndEveryFileAndLeavesTheSourceIntact()
    {
        string source = Local("portable", "data");
        var database = new LauncherDatabase(Path.Combine(source, UserDataMigration.DatabaseFile));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/one", "PC", Title: "One"));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/two", "PC", Title: "Two"));
        database.Profiles.CreateAndActivate("Player", new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        Directory.CreateDirectory(Path.Combine(source, "packages", "pack", "art"));
        File.WriteAllBytes(Path.Combine(source, "packages", "pack", "art", "image.png"), [1, 2, 3, 4]);
        Directory.CreateDirectory(Path.Combine(source, "tools"));
        File.WriteAllBytes(Path.Combine(source, "tools", "yt-dlp.exe"), [5, 6, 7]);
        Directory.CreateDirectory(Path.Combine(source, "empty-folder"));
        SqliteConnection.ClearAllPools();
        var before = UserDataMigration.Inspect(Path.Combine(source, UserDataMigration.DatabaseFile));
        byte[] sourceBytes = File.ReadAllBytes(Path.Combine(source, UserDataMigration.DatabaseFile));

        string destination = Local("repo", "user-data");
        var report = UserDataMigration.Migrate(source, destination);

        Assert.Equal(before.Version, report.SchemaVersion);
        Assert.Equal(2, report.Rows["games"]);
        Assert.Equal(before.Rows.OrderBy(pair => pair.Key), report.Rows.OrderBy(pair => pair.Key));
        Assert.Equal([1, 2, 3, 4], File.ReadAllBytes(Path.Combine(destination, "packages", "pack", "art", "image.png")));
        Assert.Equal([5, 6, 7], File.ReadAllBytes(Path.Combine(destination, "tools", "yt-dlp.exe")));
        Assert.True(Directory.Exists(Path.Combine(destination, "empty-folder")));
        Assert.True(File.Exists(Path.Combine(destination, UserDataMigration.RecordFile)));
        Assert.Equal(sourceBytes, File.ReadAllBytes(Path.Combine(source, UserDataMigration.DatabaseFile)));
        Assert.Empty(Directory.GetDirectories(Local("repo"), "user-data.incoming-*"));

        // The migrated library opens with the launcher's own code and keeps its games and profile.
        var reopened = new LauncherDatabase(Path.Combine(destination, UserDataMigration.DatabaseFile));
        Assert.Equal(2, reopened.Library.ListPage().Entries.Count);
        Assert.Equal("Player", reopened.Profiles.GetActiveProfile()?.Name);
        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public void MigrationNeverOverwritesALibraryAndLeavesNothingBehindWhenRefused()
    {
        string source = Local("old", "data");
        new LauncherDatabase(Path.Combine(source, UserDataMigration.DatabaseFile)).Library
            .Import(new GameImport(GameSource.Cloud, "https://example.test/old", "PC", Title: "Old"));
        string destination = Local("repo", "user-data");
        var newer = new LauncherDatabase(Path.Combine(destination, UserDataMigration.DatabaseFile));
        newer.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/new", "PC", Title: "New"));
        SqliteConnection.ClearAllPools();
        byte[] kept = File.ReadAllBytes(Path.Combine(destination, UserDataMigration.DatabaseFile));

        Assert.Throws<DataMigrationException>(() => UserDataMigration.Migrate(source, destination));
        Assert.Equal(kept, File.ReadAllBytes(Path.Combine(destination, UserDataMigration.DatabaseFile)));

        // Other refusals: no library in the source, a destination that is not empty, overlapping folders.
        Assert.Throws<DataMigrationException>(() => UserDataMigration.Migrate(Local("nothing"), Local("target-a")));
        Directory.CreateDirectory(Local("target-b"));
        File.WriteAllText(Local("target-b", "note.txt"), "keep");
        Assert.Throws<DataMigrationException>(() => UserDataMigration.Migrate(source, Local("target-b")));
        Assert.Equal("keep", File.ReadAllText(Local("target-b", "note.txt")));
        Assert.Throws<DataMigrationException>(() => UserDataMigration.Migrate(source, Path.Combine(source, "inner")));
        Assert.False(Directory.Exists(Local("target-a")));
        Assert.Empty(Directory.GetDirectories(_temp.FullName, "*.incoming-*", SearchOption.AllDirectories));
    }

    [Fact]
    public void ACorruptSourceIsRefusedBeforeAnythingIsWritten()
    {
        string source = Local("corrupt");
        Directory.CreateDirectory(source);
        File.WriteAllBytes(Path.Combine(source, UserDataMigration.DatabaseFile), [.. "SQLite format 3\0"u8, .. new byte[4000]]);
        Assert.ThrowsAny<Exception>(() => UserDataMigration.Migrate(source, Local("target")));
        Assert.False(Directory.Exists(Local("target")));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        _temp.Delete(recursive: true);
    }
}
