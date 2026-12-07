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
        // An empty cell reads as "" so the expected layouts stay plain string arrays.
        string[] Titles(long who = 0) => layouts.Arrange(who == 0 ? profile : who, database.Collections.List(who == 0 ? profile : who, GameFilter.All))
            .Select(game => game?.Title ?? "").ToArray();
        IReadOnlyList<GridItem?> Current() => layouts.Arrange(profile, database.Collections.List(profile, GameFilter.All));

        Assert.Equal(["Alpha", "Beta", "Delta", "Gamma"], Titles());
        Assert.False(layouts.IsCustom(profile));
        layouts.Move(profile, Current(), 0, 5);
        Assert.Equal(["", "Beta", "Delta", "Gamma", "", "Alpha"], Titles());
        layouts.Move(profile, Current(), 1, 3);
        Assert.Equal(["", "Gamma", "Delta", "Beta", "", "Alpha"], Titles());
        layouts.InsertGap(profile, Current(), 1);
        Assert.Equal(["", "", "Gamma", "Delta", "Beta", "", "Alpha"], Titles());
        layouts.RemoveGap(profile, Current(), 0);
        Assert.Equal(["", "Gamma", "Delta", "Beta", "", "Alpha"], Titles());
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.RemoveGap(profile, Current(), 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.Move(profile, Current(), 0, 2));
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.Move(profile, Current(), 1, -1));
        Assert.Equal(["Alpha", "Beta", "Delta", "Gamma"], Titles(other));

        string folder = Path.Combine(_temp.FullName, "Games");
        System.IO.File.WriteAllText(Path.Combine(folder, "aardvark.exe"), "game");
        database.Library.Import(new GameImport(GameSource.Windows, Path.Combine(folder, "aardvark.exe"), "Windows", Title: "Aardvark"));
        Assert.Equal(["", "Gamma", "Delta", "Beta", "", "Alpha", "Aardvark"], Titles());
        using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={Path.Combine(_temp.FullName, "launcher.sqlite")};Pooling=False"))
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = $"PRAGMA foreign_keys=ON; DELETE FROM games WHERE id={games["Delta"]};";
            command.ExecuteNonQuery();
        }
        Assert.Equal(["", "Gamma", "", "Beta", "", "Alpha", "Aardvark"], Titles());

        string backup = Path.Combine(_temp.FullName, "layout" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        layouts.Reset(profile);
        Assert.Equal(["Aardvark", "Alpha", "Beta", "Gamma"], Titles());
        database.Backups.Restore(backup);
        Assert.True(layouts.IsCustom(profile));
        Assert.Equal("Gamma", Titles()[1]);
        Assert.Equal((6, 3), (GridShape.For(GridTileSize.Medium).Columns, GridShape.For(GridTileSize.Medium).Rows));
    }

    [Fact]
    public void FoldersHoldGamesOrShowAFilter()
    {
        var (database, profile, games) = Library();
        long other = database.Profiles.CreateAndActivate("Other", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        var layouts = database.GridLayouts;
        IReadOnlyList<GridItem?> Current(long who = 0) => layouts.Arrange(who == 0 ? profile : who,
            database.Collections.List(who == 0 ? profile : who, GameFilter.All));
        string[] Titles(long who = 0) => Current(who).Select(item => item?.Title ?? "").ToArray();

        Assert.Throws<InvalidGridFolderException>(() => layouts.CreateFolder(profile, "  ", null, false));
        Assert.Throws<InvalidGridFolderException>(() => layouts.CreateFolder(profile, new string('x', 81), null, false));
        long favorites = layouts.CreateFolder(profile, "Mis favoritos", null, fullScreen: false);
        Assert.Equal(["Mis favoritos", "Alpha", "Beta", "Delta", "Gamma"], Titles());
        layouts.AddToFolder(profile, favorites, games["Beta"]);
        layouts.AddToFolder(profile, favorites, games["Alpha"]);
        var folder = layouts.Folders(profile).Single();
        Assert.Equal(["Beta", "Alpha"], layouts.FolderGames(profile, folder).Select(game => game.Title));
        Assert.Equal(["Mis favoritos", "Delta", "Gamma"], Titles());
        Assert.Equal(["Alpha", "Beta", "Delta", "Gamma"], Titles(other));

        long racing = layouts.CreateFolder(profile, "Carreras", new GameFilter { Genres = ["Racing"] }, fullScreen: true, Current(), 5);
        Assert.Equal(["Mis favoritos", "Delta", "Gamma", "", "", "Carreras"], Titles());
        var automatic = layouts.Folders(profile).Single(item => item.Id == racing);
        Assert.True(automatic is { Automatic: true, FullScreen: true });
        Assert.Equal(["Beta"], layouts.FolderGames(profile, automatic).Select(game => game.Title));
        Assert.Throws<InvalidGridFolderException>(() => layouts.AddToFolder(profile, racing, games["Gamma"]));
        Assert.Throws<KeyNotFoundException>(() => layouts.AddToFolder(other, favorites, games["Gamma"]));

        long second = layouts.CreateFolder(profile, "Otra", null, false);
        layouts.AddToFolder(profile, second, games["Alpha"]);
        Assert.Equal(["Beta"], layouts.FolderGames(profile, layouts.Folders(profile).Single(item => item.Id == favorites)).Select(game => game.Title));
        layouts.Move(profile, Current(), 5, 1);
        Assert.Equal(["Mis favoritos", "Carreras", "Gamma", "", "", "Delta", "Otra"], Titles());

        layouts.RemoveFromFolder(favorites, games["Beta"]);
        Assert.Equal("Beta", Titles()[^1]);
        Assert.Throws<KeyNotFoundException>(() => layouts.RemoveFromFolder(favorites, games["Beta"]));
        layouts.UpdateFolder(profile, second, "Plataformas", new GameFilter { Genres = ["Platform"] }, false);
        Assert.Contains("Alpha", Titles());
        Assert.Equal(["Alpha", "Gamma"], layouts.FolderGames(profile, layouts.Folders(profile).Single(item => item.Id == second)).Select(game => game.Title));
        Assert.Throws<KeyNotFoundException>(() => layouts.UpdateFolder(other, second, "x", null, false));

        string backup = Path.Combine(_temp.FullName, "folders" + LauncherBackups.Extension);
        layouts.AddToFolder(profile, favorites, games["Delta"]);
        database.Backups.Export(backup);
        layouts.DeleteFolder(profile, favorites);
        Assert.Contains("Delta", Titles());
        Assert.Throws<KeyNotFoundException>(() => layouts.DeleteFolder(profile, favorites));
        database.Backups.Restore(backup);
        Assert.Equal(["Delta"], layouts.FolderGames(profile, layouts.Folders(profile).Single(item => item.Id == favorites)).Select(game => game.Title));
        layouts.Reset(profile);
        Assert.Equal(["Mis favoritos", "Carreras", "Plataformas", "Alpha", "Beta", "Gamma"], Titles());
    }

    [Fact]
    public void WidgetsAreCellsAndImagesAreManagedCopies()
    {
        var (database, profile, _) = Library();
        var layouts = database.GridLayouts;
        IReadOnlyList<GridItem?> Current() => layouts.Arrange(profile, database.Collections.List(profile, GameFilter.All));
        string png = Path.Combine(_temp.FullName, "poster.png");
        File.WriteAllBytes(png, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR4nGP4z8DwHwAFAAH/iZk9HQAAAABJRU5ErkJggg=="));
        string copy = Path.Combine(_temp.FullName, "copy.PNG");
        File.Copy(png, copy);
        string badGif = Path.Combine(_temp.FullName, "broken.gif");
        File.WriteAllText(badGif, "GIF89a");

        Assert.Throws<ArgumentException>(() => layouts.CreateWidget(profile, GridWidgetKind.Image));
        Assert.Throws<ArgumentException>(() => layouts.CreateWidget(profile, GridWidgetKind.Clock, png));
        Assert.Throws<InvalidDataException>(() => layouts.CreateWidget(profile, GridWidgetKind.Image, Path.ChangeExtension(png, ".txt")));
        Assert.Throws<InvalidDataException>(() => layouts.CreateWidget(profile, GridWidgetKind.Image, badGif));
        Assert.Throws<FileNotFoundException>(() => layouts.CreateWidget(profile, GridWidgetKind.Image, Path.Combine(_temp.FullName, "none.png")));
        Assert.Empty(layouts.Widgets(profile));

        long busy = layouts.CreateWidget(profile, GridWidgetKind.PlayTime, null, Current(), 1);
        Assert.Equal(busy, Current()[4]!.Widget!.Id);
        layouts.DeleteWidget(profile, busy);
        long clock = layouts.CreateWidget(profile, GridWidgetKind.Clock, null, Current(), 6);
        Assert.Equal(GridWidgetKind.Clock, Current()[6]!.Widget!.Kind);
        Assert.Null(Current()[5]);
        long image = layouts.CreateWidget(profile, GridWidgetKind.Image, png);
        long same = layouts.CreateWidget(profile, GridWidgetKind.Image, copy);
        var widgets = layouts.Widgets(profile);
        string media = widgets.Single(widget => widget.Id == image).Media!;
        Assert.Equal(media, widgets.Single(widget => widget.Id == same).Media);
        Assert.Equal(".png", Path.GetExtension(media));
        Assert.NotNull(database.GridMedia.PathOf(media));
        Assert.Null(database.GridMedia.PathOf("../launcher.sqlite"));
        Assert.Equal(new[] { GridWidgetKind.Image, GridWidgetKind.Image }, Current().Skip(Current().Count - 2).Select(item => item!.Widget!.Kind));

        layouts.Move(profile, Current(), 6, 0);
        Assert.Equal(clock, Current()[0]!.Widget!.Id);
        layouts.DeleteWidget(profile, image);
        Assert.NotNull(database.GridMedia.PathOf(media));
        layouts.DeleteWidget(profile, same);
        Assert.Null(database.GridMedia.PathOf(media));
        Assert.Throws<KeyNotFoundException>(() => layouts.DeleteWidget(profile, same));

        string backup = Path.Combine(_temp.FullName, "widgets" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        layouts.DeleteWidget(profile, clock);
        database.Backups.Restore(backup);
        Assert.Equal(clock, Current()[0]!.Widget!.Id);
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
