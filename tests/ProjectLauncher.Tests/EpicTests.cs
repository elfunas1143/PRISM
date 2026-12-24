using System.Text.Json;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class EpicTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-epic-test-");
    private string Manifests => Directory.CreateDirectory(Path.Combine(_temp.FullName, "Manifests")).FullName;

    [Fact]
    public void DetectsBaseGamesAndIgnoresAddOnsToolsAndIncompleteInstalls()
    {
        string installed = MakeInstall("Installed");
        Write("base", installed);
        Write("edition", installed, catalog: "c2", app: "Deluxe", parent: "Deluxe");
        Write("dlc", installed, catalog: "c3", app: "DLC", parent: "Base");
        Write("tool", installed, catalog: "c4", app: "UE_5", categories: ["applications"]);
        Write("pending", installed, catalog: "c5", app: "Pending", incomplete: true);
        Write("missing", Path.Combine(_temp.FullName, "Missing"), catalog: "c6");
        Write("unsafe", installed, catalog: "c7", executable: "../outside.exe");
        var scan = EpicScanner.Scan(Manifests);
        Assert.Equal(2, scan.Games.Count);
        Assert.Contains(scan.Games, game => game.ProductKey == "fixture:c1:Base");
        Assert.Contains(scan.Games, game => game.ProductKey == "fixture:c2:Deluxe");
        Assert.Equal(4, scan.OtherApps);
        Assert.Equal(1, scan.Unreadable);
        Assert.False(scan.Complete);
    }

    [Fact]
    public void ImportsOnlyTheChosenGamesAndKeepsTheOnesAlreadyInTheLibrary()
    {
        string install = MakeInstall("First");
        Write("base", install);
        Write("other", install, "c2", "Other");
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        database.Profiles.CreateAndActivate("Tester", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid), MetadataMode.Automatic);
        var scan = EpicScanner.Scan(Manifests);
        Assert.Equal(2, scan.Games.Count);

        Assert.Empty(database.Epic.KnownGames());
        Assert.Equal(1, database.Epic.Import(scan, false, new HashSet<string> { "fixture:c2:Other" }).Added);
        Assert.Equal(new[] { "fixture:c2:Other" }, database.Epic.KnownGames());
        Assert.Equal(1, database.Epic.Import(scan, false, new HashSet<string> { "fixture:c1:Base" }).Added);
        Assert.Equal(2, database.Library.ListPage().Entries.Count);
    }

    [Fact]
    public void RefreshPreservesIdentityThroughChangesAndOnlyMarksAbsenceAfterACompleteScan()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Tester", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid),
            MetadataMode.Automatic);
        string install = MakeInstall("First");
        Write("base", install);
        var reviewed = EpicScanner.Scan(Manifests);
        Assert.Empty(database.Library.ListPage().Entries);
        Write("other", install, "c2", "Other");
        Assert.Throws<EpicScanChangedException>(() => database.Epic.Import(reviewed, autoRefresh: true));
        Assert.Empty(database.Library.ListPage().Entries);
        File.Delete(Path.Combine(Manifests, "other.item"));
        Assert.Equal(1, database.Epic.Import(reviewed, autoRefresh: true).Added);
        var entry = Assert.Single(database.Library.ListPage(source: GameSource.Epic).Entries);
        Assert.Equal(GameAvailability.Installed, entry.Availability);
        Assert.Empty(database.Library.ListPage(source: GameSource.Cloud).Entries);
        Assert.Equal(MetadataState.Waiting, database.Metadata.Review(entry.Id)?.State);
        database.Library.UpdateTitle(entry.Id, "Manual title");
        database.Library.SavePersonalDetails(profile, entry.Id, new(Favorite: true));

        string moved = MakeInstall("Moved");
        Write("base", moved);
        Assert.True(database.Epic.RefreshIfEnabled());
        Assert.Equal(moved, Assert.Single(database.Library.ListByPlatform("Windows")).InstallPath);
        string manifest = Path.Combine(Manifests, "base.item");
        File.WriteAllText(manifest, "{");
        Assert.True(database.Epic.RefreshIfEnabled());
        Assert.Equal(moved, Assert.Single(database.Library.ListPage().Entries).InstallPath);
        File.Delete(manifest);
        Assert.True(database.Epic.RefreshIfEnabled());
        Assert.Equal(GameAvailability.NotInstalled, Assert.Single(database.Library.ListPage().Entries).Availability);
        Write("base", install);
        Assert.True(database.Epic.RefreshIfEnabled());
        var restored = Assert.Single(database.Library.ListPage(source: GameSource.Epic, profileId: profile, favoriteOnly: true).Entries);
        Assert.Equal(entry.Id, restored.Id);
        Assert.Equal("Manual title", restored.Title);
        Assert.Equal(install, restored.InstallPath);
        database.Epic.DisableAutoRefresh();
        Assert.False(database.Epic.RefreshIfEnabled());
        File.Delete(manifest);
        database.Epic.CheckKnownInstallations();
        var missing = Assert.Single(database.Library.ListPage().Entries);
        Assert.Equal(entry.Id, missing.Id);
        Assert.Equal(GameAvailability.NotInstalled, missing.Availability);
        Assert.True(GameLauncher.Plan(missing) is
        {
            Action: LaunchAction.Install,
            Target: "com.epicgames.launcher://apps/fixture%3Ac1%3ABase?action=install",
            Observable: false
        });
        database.Library.Remove(entry.Id, exclude: true);
        Write("base", install);
        Assert.Empty(database.Epic.Detect(Manifests).Games);
        Assert.Equal(0, database.Epic.Import(EpicScanner.Scan(Manifests), false).Added);
    }

    private string MakeInstall(string name)
    {
        string path = Directory.CreateDirectory(Path.Combine(_temp.FullName, name)).FullName;
        File.WriteAllText(Path.Combine(path, "fixture.exe"), "Synthetic installation");
        return path;
    }

    private void Write(string name, string path, string catalog = "c1", string app = "Base", string parent = "",
        string[]? categories = null, bool incomplete = false, string executable = "fixture.exe") =>
        File.WriteAllText(Path.Combine(Manifests, name + ".item"), JsonSerializer.Serialize(new
        {
            AppName = app, CatalogNamespace = "fixture", CatalogItemId = catalog, DisplayName = "Epic " + app,
            InstallLocation = path, LaunchExecutable = executable, MainGameAppName = parent,
            AppCategories = categories ?? ["games", "applications"], bIsIncompleteInstall = incomplete
        }));

    public void Dispose() => _temp.Delete(recursive: true);
}
