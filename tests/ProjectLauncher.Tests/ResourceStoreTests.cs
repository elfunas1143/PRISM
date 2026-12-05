using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ResourceStoreTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-media-test-");
    private string Local(string name) => Path.Combine(_temp.FullName, name);

    [Fact]
    public async Task SharedBytesSurviveReplacementAndLastReferenceControlsCleanup()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long first = Game(database, "One", "First");
        long second = Game(database, "Two", "Second");
        var resources = database.Resources;
        string input = Fixture("asset.png", [1, 2, 3, 4]);
        string alternative = Fixture("alt.png", [5, 6, 7]);

        await Task.WhenAll(
            Task.Run(() => resources.Import(first, ResourceKind.Icon, input)),
            Task.Run(() => resources.Import(second, ResourceKind.Background, input)),
            Task.Run(() => resources.Import(second, ResourceKind.Logo, input)));
        Assert.Equal(new ResourceUsage(4, 1, 0), resources.Usage());
        Assert.Equal(new ResourceUsage(4, 1, 0), resources.Usage(platform: "second"));
        Assert.Equal(new ResourceUsage(0, 0, 0), resources.Usage(LauncherInterface.Shelf, gameId: first));
        Assert.Single(Directory.EnumerateFiles(Local("media/objects")));

        resources.Import(first, ResourceKind.Icon, alternative);
        Assert.Equal(new ResourceUsage(7, 2, 0), resources.Usage());
        resources.Remove(second, ResourceKind.Logo, 0);
        Assert.Equal(2, Directory.EnumerateFiles(Local("media/objects")).Count());
        resources.Remove(second, ResourceKind.Background, 0);
        Assert.Equal(new ResourceUsage(3, 1, 0), resources.Usage());
        Assert.Single(Directory.EnumerateFiles(Local("media/objects")));
        Assert.True(File.Exists(input));
    }

    [Fact]
    public void DisablingResourcesCanKeepFilesOrRemoveOnlyAssociationsUnusedByOtherProfiles()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        var defaults = new ProfileSettings(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
        long first = database.Profiles.CreateAndActivate("First", defaults);
        long second = database.Profiles.CreateAndActivate("Second", defaults);
        long game = Game(database, "Game", "Windows");
        string source = Fixture("shared.png", [1, 2, 3]);
        database.Resources.Import(game, ResourceKind.Icon, source);
        database.Resources.Import(game, ResourceKind.Logo, source);
        var disabled = defaults with
        {
            Resources = new ResourcePreferences(ResourcePreferences.AllKinds & ~ResourcePreferences.Bit(ResourceKind.Icon))
        };
        database.Profiles.UpdateSettings(first, disabled, cleanDisabledResources: true);
        Assert.Equal(2, database.Resources.List(game).Count);
        Assert.Equal(3, database.Resources.Usage(preferences: disabled.Resources).Bytes);
        Assert.Equal(3, database.Resources.Usage(kind: ResourceKind.Icon).Bytes);
        database.Profiles.UpdateSettings(second, disabled);
        Assert.Equal(2, database.Resources.List(game).Count);
        database.Profiles.UpdateSettings(second, defaults);
        database.Profiles.UpdateSettings(second, disabled, cleanDisabledResources: true);
        Assert.Equal(ResourceKind.Logo, Assert.Single(database.Resources.List(game)).Kind);
        Assert.Equal(new ResourceUsage(3, 1, 0), database.Resources.Usage());
        Assert.True(File.Exists(source));
    }

    [Fact]
    public void ResourceCollectionsKeepDistinctItemsAndUnsupportedFilesAreRejected()
    {
        var database = new LauncherDatabase(Local("library.sqlite"));
        long game = Game(database, "Game", "Console");
        var resources = database.Resources;
        var first = Fixture("one.png", [1, 2]);
        var second = Fixture("two.png", [3, 4]);
        resources.Import(game, ResourceKind.Screenshot, first);
        resources.Import(game, ResourceKind.Screenshot, first);
        resources.Import(game, ResourceKind.Screenshot, second);
        Assert.Equal(2, resources.List(game).Count);
        Assert.Throws<ArgumentException>(() => resources.Import(game, ResourceKind.Manual, Fixture("wrong.exe", [8, 9])));
        Assert.Throws<InvalidDataException>(() => resources.Import(game, ResourceKind.Screenshot, Fixture("empty.png", [])));
        Assert.Equal(new ResourceUsage(4, 2, 0), resources.Usage(kind: ResourceKind.Screenshot));
    }

    [Fact]
    public void BackupKeepsResourceAssociationsAndDoesNotIncludeFiles()
    {
        var source = new LauncherDatabase(Local("source/library.sqlite"));
        long game = Game(source, "Game", "Console");
        string input = Fixture("manual.pdf", [1, 2, 3]);
        source.Resources.Import(game, ResourceKind.Manual, input);
        string backup = Local("media.plbackup");
        source.Backups.Export(backup);

        var destination = new LauncherDatabase(Local("destination/library.sqlite"));
        destination.Backups.Restore(backup);
        Assert.False(Assert.Single(destination.Resources.List(game)).Present);
        Assert.Equal(new ResourceUsage(0, 0, 1), destination.Resources.Usage());
        destination.Resources.Import(game, ResourceKind.Manual, input);
        Assert.Equal(new ResourceUsage(3, 1, 0), destination.Resources.Usage());

        destination.Backups.Reset();
        Assert.Empty(destination.Resources.List(game));
        Assert.Empty(Directory.EnumerateFiles(Local("destination/media/objects")));
        Assert.True(Assert.Single(source.Resources.List(game)).Present);
        Assert.True(File.Exists(input));
    }

    private long Game(LauncherDatabase database, string name, string platform)
    {
        database.Library.Import(new GameImport(GameSource.Cloud, "https://example.com/" + name, platform, Title: name));
        return Assert.Single(database.Library.ListPage(name).Entries).Id;
    }

    private string Fixture(string name, byte[] bytes)
    {
        string path = Local(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
