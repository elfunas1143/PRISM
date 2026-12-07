using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class CollectionTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-collection-test-");

    [Fact]
    public void CombinesCriteriaPerProfile()
    {
        var (database, profile, games) = Library();
        long other = database.Profiles.CreateAndActivate("Other", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        var collections = database.Collections;
        string[] Titles(GameFilter filter, long who = 0) => collections.List(who == 0 ? profile : who, filter).Select(game => game.Title).ToArray();

        Assert.Equal(["Alpha", "Beta", "Delta", "Gamma"], Titles(GameFilter.All));
        Assert.Equal(["Alpha", "Beta"], Titles(new() { Platforms = ["super console"] }));
        Assert.Equal(["Alpha", "Gamma"], Titles(new() { Genres = ["PLATFORM"] }));
        Assert.Equal(["Alpha"], Titles(new() { Genres = ["Platform"], Platforms = ["Super Console"] }));
        Assert.Equal(["Alpha", "Beta", "Gamma"], Titles(new() { Genres = ["Platform", "Racing"] }));
        Assert.Equal(["Beta"], Titles(new() { Franchises = ["Speed"] }));
        Assert.Equal(["Gamma"], Titles(new() { Tags = ["co-op"] }));
        Assert.Equal(["Delta"], Titles(new() { Sources = [GameSource.Cloud] }));
        Assert.Equal(["Alpha", "Delta", "Gamma"], Titles(new() { PlayableOnly = true }));
        Assert.Equal(["Gamma"], Titles(new() { FavoritesOnly = true }));
        Assert.Empty(Titles(new() { FavoritesOnly = true }, other));
        Assert.Equal(["Gamma"], Titles(new() { Statuses = [GameStatus.Completed] }));
        Assert.Equal(["Alpha", "Beta", "Delta"], Titles(new() { Statuses = [GameStatus.Pending] }));
        Assert.Equal(["Beta", "Alpha"], Titles(new() { RecentOnly = true }));
        Assert.Equal(["Beta"], Titles(new() { RecentOnly = true, Franchises = ["speed"] }));
        Assert.Empty(Titles(new() { RecentOnly = true }, other));

        var values = collections.Values();
        Assert.Equal(["Cloud", "Super Console", "Windows"], values.Platforms);
        Assert.Equal(["Platform", "Puzzle", "Racing"], values.Genres);
        Assert.Equal(["Co-op", "Retro"], values.Tags);
        Assert.Equal([GameSource.Windows, GameSource.Rom, GameSource.Cloud], values.Sources);
        _ = games;
    }

    [Fact]
    public void GridPreferencesAreSavedPerProfileAndKeptInBackups()
    {
        var (database, profile, _) = Library();
        var collections = database.Collections;
        Assert.Equal(new GridPreferences(GameFilter.All).Collection.ToJson(), collections.GetGridPreferences(profile).Collection.ToJson());

        var filter = new GameFilter { Platforms = [" Windows ", "windows"], Genres = ["Puzzle"], FavoritesOnly = true };
        collections.SaveGridPreferences(profile, new(filter, GridNavigation.Vertical, GridTileSize.Large));
        var saved = collections.GetGridPreferences(profile);
        Assert.Equal(["Windows"], saved.Collection.Platforms);
        Assert.True(saved.Collection.Equivalent(filter.Normalize()));
        Assert.Equal((GridNavigation.Vertical, GridTileSize.Large), (saved.Navigation, saved.TileSize));
        Assert.Throws<ArgumentException>(() => collections.SaveGridPreferences(profile, new(new() { Sources = [(GameSource)99] })));
        Assert.Throws<ArgumentOutOfRangeException>(() => collections.SaveGridPreferences(profile, new(GameFilter.All, (GridNavigation)7)));
        Assert.Throws<ArgumentException>(() => collections.SaveGridPreferences(profile,
            new(new() { Tags = Enumerable.Range(0, 51).Select(index => $"tag {index}").ToArray() })));

        string backup = Path.Combine(_temp.FullName, "grid" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        database.Backups.Reset();
        database.Backups.Restore(backup);
        Assert.Equal(GridTileSize.Large, collections.GetGridPreferences(profile).TileSize);
    }

    [Fact]
    public void FreeLayoutKeepsGapsAndAppendsNewGames()
    {
        var (database, profile, games) = Library();
        long other = database.Profiles.CreateAndActivate("Other", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        var layouts = database.GridLayouts;
        string?[] Titles(long who = 0) => layouts.Arrange(who == 0 ? profile : who, database.Collections.List(who == 0 ? profile : who, GameFilter.All))
            .Select(game => game?.Title).ToArray();
        IReadOnlyList<GameEntry?> Current() => layouts.Arrange(profile, database.Collections.List(profile, GameFilter.All));

        Assert.Equal(["Alpha", "Beta", "Delta", "Gamma"], Titles());
        Assert.False(layouts.IsCustom(profile));
        layouts.Move(profile, Current(), 0, 5);
        Assert.Equal([null, "Beta", "Delta", "Gamma", null, "Alpha"], Titles());
        layouts.Move(profile, Current(), 1, 3);
        Assert.Equal([null, "Gamma", "Delta", "Beta", null, "Alpha"], Titles());
        layouts.InsertGap(profile, Current(), 1);
        Assert.Equal([null, null, "Gamma", "Delta", "Beta", null, "Alpha"], Titles());
        layouts.RemoveGap(profile, Current(), 0);
        Assert.Equal([null, "Gamma", "Delta", "Beta", null, "Alpha"], Titles());
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.RemoveGap(profile, Current(), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.Move(profile, Current(), 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.Move(profile, Current(), 1, -1));
        Assert.Equal(["Alpha", "Beta", "Delta", "Gamma"], Titles(other));

        string folder = Path.Combine(_temp.FullName, "Games");
        System.IO.File.WriteAllText(Path.Combine(folder, "aardvark.exe"), "game");
        database.Library.Import(new GameImport(GameSource.Windows, Path.Combine(folder, "aardvark.exe"), "Windows", Title: "Aardvark"));
        Assert.Equal([null, "Gamma", "Delta", "Beta", null, "Alpha", "Aardvark"], Titles());
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(_temp.FullName, "launcher.sqlite")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA foreign_keys=ON; DELETE FROM games WHERE id={games["Delta"]};";
            command.ExecuteNonQuery();
        }
        Assert.Equal([null, "Gamma", null, "Beta", null, "Alpha", "Aardvark"], Titles());

        string backup = Path.Combine(_temp.FullName, "layout" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        layouts.Reset(profile);
        Assert.Equal(["Aardvark", "Alpha", "Beta", "Gamma"], Titles());
        database.Backups.Restore(backup);
        Assert.True(layouts.IsCustom(profile));
        Assert.Equal("Gamma", Titles()[1]);
        Assert.Equal((6, 3), (GridShape.For(GridTileSize.Medium).Columns, GridShape.For(GridTileSize.Medium).Rows));
    }

    private (LauncherDatabase Database, long Profile, Dictionary<string, long> Games) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        string folder = Directory.CreateDirectory(Path.Combine(_temp.FullName, "Games")).FullName;
        string File(string name)
        {
            string path = Path.Combine(folder, name);
            System.IO.File.WriteAllText(path, "game");
            return path;
        }
        database.Library.Import(new GameImport(GameSource.Rom, File("alpha.sfc"), "Super Console", Title: "Alpha"));
        database.Library.Import(new GameImport(GameSource.Rom, File("missing.sfc"), "super console", Title: "Beta"));
        database.Library.Import(new GameImport(GameSource.Windows, File("gamma.exe"), "Windows", Title: "Gamma"));
        database.Library.Import(new GameImport(GameSource.Cloud, "https://play.example.test/delta", "Cloud", Title: "Delta"));
        System.IO.File.Delete(Path.Combine(folder, "missing.sfc"));
        var games = database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id);
        database.Metadata.SaveDetails(games["Alpha"], new GameDetails(Genre: "Platform, Puzzle", Tags: "Retro"));
        database.Metadata.SaveDetails(games["Beta"], new GameDetails(Genre: "Racing", Franchise: "Speed; Kart"));
        database.Metadata.SaveDetails(games["Gamma"], new GameDetails(Genre: "platform", Tags: "Co-op;retro"));
        database.Library.SavePersonalDetails(profile, games["Gamma"], new PersonalGameDetails(Favorite: true, Status: GameStatus.Completed));
        var start = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
        database.Sessions.Close(database.Sessions.Begin(profile, games["Alpha"], start));
        database.Sessions.Close(database.Sessions.Begin(profile, games["Beta"], start.AddHours(1)));
        return (database, profile, games);
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
