using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

/// <summary>R13: the global search, the library filters and the original icons of the external applications.</summary>
public sealed class LibraryBrowsingTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("launcher-browsing-test-");

    [Fact]
    public void SearchIgnoresCaseAndAccentsAndRanksTheBestMatchFirst()
    {
        Assert.Equal("pokemon rojo", SearchText.Fold("  Pokémon   ROJO "));
        Assert.Equal(0, SearchText.Score("Pokémon", "pokemon"));
        Assert.Equal(1, SearchText.Score("Pokémon Rojo", "poke"));
        Assert.Equal(2, SearchText.Score("Super Mario Galaxy", "mario"));
        Assert.Equal(3, SearchText.Score("Kart Mario", "mario kart"));
        Assert.Equal(SearchText.NoMatch, SearchText.Score("Halo", "zelda"));

        string[] titles = ["Dr. Mario", "Mario Kart 8", "Mario", "Super Mario 64", "Halo"];
        Assert.Equal(["Mario", "Mario Kart 8", "Dr. Mario", "Super Mario 64"], SearchText.Rank(titles, "MARIO", title => [title]));
        Assert.Equal(["Mario"], SearchText.Rank(titles, "mario", title => [title], limit: 1));
        Assert.Empty(SearchText.Rank(titles, "zzz", title => [title]));
    }

    [Fact]
    public void LibraryFiltersCombinePlatformSourceFavoritesStatusInstallationAndCollection()
    {
        string file = Path.Combine(_directory.FullName, "game.exe");
        File.WriteAllText(file, "");
        GameEntry[] games =
        [
            new(1, GameSource.Windows, file, "Éxito", "Windows", "") { Personal = new(Favorite: true, Status: GameStatus.Playing) },
            new(2, GameSource.Rom, Path.Combine(_directory.FullName, "missing.iso"), "Exodus", "PlayStation 2", "Platinum"),
            new(3, GameSource.Steam, "steam://rungameid/1", "Steam game", "Windows", "") { InstallPath = _directory.FullName },
            new(4, GameSource.Steam, "steam://rungameid/2", "Uninstalled", "Windows", "") { InstallPath = Path.Combine(_directory.FullName, "none") },
            new(5, GameSource.Cloud, "https://example.invalid/play", "Cloud", "Cloud", "") { Personal = new(Status: GameStatus.Completed) }
        ];

        Assert.Equal(5, LibraryBrowsing.Apply(games, LibraryQuery.All).Count);
        Assert.True(LibraryQuery.All.IsEmpty);
        Assert.Equal([1, 2], LibraryBrowsing.Apply(games, new LibraryQuery { Text = "ex" }).Select(game => game.Id));
        Assert.Equal([2], LibraryBrowsing.Apply(games, new LibraryQuery { Text = "platinum" }).Select(game => game.Id));
        Assert.Equal([2], LibraryBrowsing.Apply(games, new LibraryQuery { Platform = "playstation 2" }).Select(game => game.Id));
        Assert.Equal([3, 4], LibraryBrowsing.Apply(games, new LibraryQuery { Source = GameSource.Steam }).Select(game => game.Id));
        Assert.Equal([1], LibraryBrowsing.Apply(games, new LibraryQuery { FavoritesOnly = true }).Select(game => game.Id));
        Assert.Equal([5], LibraryBrowsing.Apply(games, new LibraryQuery { Status = GameStatus.Completed }).Select(game => game.Id));
        Assert.Equal([1, 3, 5], LibraryBrowsing.Apply(games, new LibraryQuery { Install = LibraryInstallFilter.Installed }).Select(game => game.Id));
        Assert.Equal([2, 4], LibraryBrowsing.Apply(games, new LibraryQuery { Install = LibraryInstallFilter.NotInstalled }).Select(game => game.Id));
        Assert.Equal([4], LibraryBrowsing.Apply(games, new LibraryQuery { Collection = new HashSet<long> { 2, 4 }, Source = GameSource.Steam })
            .Select(game => game.Id));
        Assert.Equal(["Cloud", "PlayStation 2", "Windows"], LibraryBrowsing.Platforms(games));
    }

    [Fact]
    public void LibraryFiltersWorkOnTheStoredLibrary()
    {
        var database = new LauncherDatabase(Path.Combine(_directory.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Ana", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        string first = Path.Combine(_directory.FullName, "Pokémon.exe"), second = Path.Combine(_directory.FullName, "Halo.exe");
        File.WriteAllText(first, "");
        File.WriteAllText(second, "");
        database.Library.Import(new GameImport(GameSource.Windows, first, "Windows"));
        database.Library.Import(new GameImport(GameSource.Windows, second, "Windows"));
        var games = database.Library.ListAll(profile);
        database.Library.SavePersonalDetails(profile, games.Single(game => game.Title == "Halo").Id, new PersonalGameDetails(Favorite: true));

        var stored = database.Library.ListAll(profile);
        Assert.Equal(["Pokémon"], LibraryBrowsing.Apply(stored, new LibraryQuery { Text = "POKEMON" }).Select(game => game.Title));
        Assert.Equal(["Halo"], LibraryBrowsing.Apply(stored, new LibraryQuery { FavoritesOnly = true }).Select(game => game.Title));
    }

    [Fact]
    public void ExtractsTheOriginalIconOfARealWindowsApplication()
    {
        Assert.True(OperatingSystem.IsWindows(), "The launcher and its tests run on Windows.");
        string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Assert.True(File.Exists(explorer));

        var icon = AppIcons.Extract(explorer);

        Assert.NotNull(icon);
        Assert.True(icon.Width >= 32 && icon.Width == icon.Height, $"icon {icon.Width}x{icon.Height}");
        Assert.Equal(icon.Width * icon.Height * 4, icon.Rgba.Length);
        Assert.True(icon.HasVisiblePixels);
        // An icon has see-through corners or at least some colour that is not plain black.
        Assert.Contains(Enumerable.Range(0, icon.Width * icon.Height), pixel => icon.Rgba[pixel * 4] + icon.Rgba[pixel * 4 + 1] + icon.Rgba[pixel * 4 + 2] > 60);
        Assert.Null(AppIcons.Extract(Path.Combine(_directory.FullName, "missing.exe")));
    }

    [Fact]
    public void TrimsAnIconDrawnInTheCornerOfALargerCanvas()
    {
        var rgba = new byte[256 * 256 * 4];
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
                rgba[(y * 256 + x) * 4 + 3] = 255;
        var canvas = new IconPixels(256, 256, rgba);

        Assert.True(AppIcons.SmallInCorner(canvas));
        var trimmed = AppIcons.Trim(canvas);
        Assert.Equal(32, trimmed.Width);
        Assert.Equal(32, trimmed.Height);
        Assert.All(Enumerable.Range(0, 32 * 32), pixel => Assert.Equal(255, trimmed.Rgba[pixel * 4 + 3]));
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        _directory.Delete(recursive: true);
    }
}
