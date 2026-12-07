using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class XmbTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-xmb-test-");

    [Fact]
    public void PreferencesValidateAndKeepTheBackgroundUntilUnused()
    {
        var (database, profile, _) = Library();
        var xmb = database.Xmb;
        Assert.Equal(XmbPreferences.Default, xmb.GetPreferences(profile));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, XmbPreferences.Default with { WaveColor = "nope" }));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, XmbPreferences.Default with { Representation = (XmbRepresentation)7 }));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, XmbPreferences.Default with { BackgroundImage = "missing.png" }));

        string image = Path.Combine(_temp.FullName, "sky.png");
        File.WriteAllBytes(image, Png());
        string background = database.GridMedia.Import(image);
        xmb.SavePreferences(profile, XmbPreferences.Default with
        {
            WaveColor = "#FF8800", BackgroundColor = "102030", BackgroundImage = background, Representation = XmbRepresentation.Booklet, Music = false
        });
        var stored = xmb.GetPreferences(profile);
        Assert.Equal(("ff8800", "102030", background, XmbRepresentation.Booklet, false),
            (stored.WaveColor, stored.BackgroundColor, stored.BackgroundImage, stored.Representation, stored.Music));
        Assert.Equal(0, database.GridMedia.PruneUnused());
        Assert.NotNull(database.GridMedia.PathOf(background));

        string backup = Path.Combine(_temp.FullName, "xmb" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        xmb.SavePreferences(profile, stored with { BackgroundImage = null });
        Assert.Null(database.GridMedia.PathOf(background));
        database.Backups.Restore(backup);
        Assert.Equal(background, xmb.GetPreferences(profile).BackgroundImage);
        database.Backups.Reset();
        Assert.Equal(XmbPreferences.Default, xmb.GetPreferences(database.Profiles.CreateAndActivate("Again", Settings)));
    }

    [Fact]
    public void GamesFollowTheGlobalRepresentationUnlessTheyHaveAnException()
    {
        var (database, profile, games) = Library();
        var xmb = database.Xmb;
        long other = database.Profiles.CreateAndActivate("Other", Settings);
        Assert.Equal(XmbRepresentation.Physical, xmb.Effective(profile, games["Alpha"]));

        xmb.SetException(profile, games["Alpha"], XmbRepresentation.None);
        xmb.SavePreferences(profile, xmb.GetPreferences(profile) with { Representation = XmbRepresentation.Booklet });
        Assert.Equal(XmbRepresentation.None, xmb.Effective(profile, games["Alpha"]));
        Assert.Equal(XmbRepresentation.Booklet, xmb.Effective(profile, games["Beta"]));
        // Exceptions belong to one profile.
        Assert.Equal(XmbRepresentation.Physical, xmb.Effective(other, games["Alpha"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => xmb.SetException(profile, games["Beta"], (XmbRepresentation)5));

        xmb.SetException(profile, games["Alpha"], XmbRepresentation.Physical);
        Assert.Equal(XmbRepresentation.Physical, xmb.GetException(profile, games["Alpha"]));
        xmb.SetException(profile, games["Alpha"], null);
        Assert.Null(xmb.GetException(profile, games["Alpha"]));
        Assert.Equal(XmbRepresentation.Booklet, xmb.Effective(profile, games["Alpha"]));

    }

    [Fact]
    public void CategoriesArePlatformsThenCollectionsIndependentOfTheShelfOrder()
    {
        var (database, profile, games) = Library();
        long favorites = database.UserCollections.Create(profile, "Favoritos", null);
        database.UserCollections.Add(profile, favorites, games["Gamma"]);
        database.UserCollections.Add(profile, favorites, games["Alpha"]);
        database.UserCollections.Create(profile, "Windows y más", new GameFilter { Platforms = ["Windows"] });
        var rows = database.Shelves.Rows(profile);
        database.Shelves.MoveRow(profile, rows, 3, 0);
        database.Shelves.MoveGame(profile, database.Shelves.Rows(profile), ShelfStore.PlatformKey("PlayStation"), 0, 2);

        var categories = database.Xmb.Categories(profile);
        Assert.Equal(["PlayStation", "Windows", "Favoritos", "Windows y más"], categories.Select(row => row.Name).ToArray());
        Assert.Equal(["Alpha", "Beta", "Gamma"], categories[0].Games.Select(game => game.Title).ToArray());
        Assert.Equal(["Alpha", "Gamma"], categories[2].Games.Select(game => game.Title).ToArray());
        Assert.True(categories[3].Collection!.Automatic);
        Assert.Equal(["Delta"], categories[3].Games.Select(game => game.Title).ToArray());
    }

    [Fact]
    public void MusicIsReadWholeOrNotAtAll()
    {
        var (database, _, games) = Library();
        Assert.Null(database.Resources.ReadMusic(games["Alpha"]));
        string theme = Path.Combine(_temp.FullName, "Theme.OGG");
        byte[] bytes = Enumerable.Range(0, 4096).Select(value => (byte)value).ToArray();
        File.WriteAllBytes(theme, bytes);
        database.Resources.Import(games["Alpha"], ResourceKind.Music, theme);
        var music = database.Resources.ReadMusic(games["Alpha"]);
        Assert.NotNull(music);
        Assert.Equal(".ogg", music.Value.Extension);
        Assert.Equal(bytes, music.Value.Bytes);
    }

    private static readonly ProfileSettings Settings = new(LauncherLanguage.Spanish, LauncherInterface.Xmb, LauncherInterface.Xmb);

    private (LauncherDatabase Database, long Profile, Dictionary<string, long> Games) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", Settings);
        string File(string name)
        {
            string path = Path.Combine(_temp.FullName, name);
            System.IO.File.WriteAllText(path, "game");
            return path;
        }
        database.Library.Import(new GameImport(GameSource.Rom, File("alpha.cue"), "PlayStation", Title: "Alpha"));
        database.Library.Import(new GameImport(GameSource.Rom, File("beta.cue"), "PlayStation", Title: "Beta"));
        database.Library.Import(new GameImport(GameSource.Rom, File("gamma.cue"), "PlayStation", Title: "Gamma"));
        database.Library.Import(new GameImport(GameSource.Windows, File("delta.exe"), "Windows", Title: "Delta"));
        return (database, profile, database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id));
    }

    private static byte[] Png() => Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
