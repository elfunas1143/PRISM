using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ShelfTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-shelf-test-");

    [Fact]
    public void RowsArePlatformsThenCollectionsAndFollowTheChosenOrders()
    {
        var (database, profile, games) = Library();
        var shelves = database.Shelves;
        string[] Names() => shelves.Rows(profile).Select(row => row.Name).ToArray();
        string[] Titles(string shelf) => shelves.Rows(profile).Single(row => row.Name == shelf).Games.Select(game => game.Title).ToArray();

        Assert.Equal(["PlayStation", "Windows"], Names());
        Assert.Equal(["Alpha", "Beta", "Gamma"], Titles("PlayStation"));

        long favorites = database.UserCollections.Create(profile, "Favoritos", null);
        long automatic = database.UserCollections.Create(profile, "Carreras", new GameFilter { Genres = ["Racing"] });
        Assert.Throws<InvalidCollectionNameException>(() => database.UserCollections.Create(profile, "favoritos", null));
        Assert.Throws<InvalidCollectionNameException>(() => database.UserCollections.Create(profile, "  ", null));
        database.UserCollections.Add(profile, favorites, games["Gamma"]);
        database.UserCollections.Add(profile, favorites, games["Alpha"]);
        database.UserCollections.Add(profile, favorites, games["Alpha"]);
        Assert.Throws<InvalidOperationException>(() => database.UserCollections.Add(profile, automatic, games["Alpha"]));
        Assert.Equal(["PlayStation", "Windows", "Carreras", "Favoritos"], Names());
        Assert.Equal(["Beta"], Titles("Carreras"));
        // Under the automatic title order a manual collection is still shown by title.
        Assert.Equal(["Alpha", "Gamma"], Titles("Favoritos"));

        shelves.SavePreferences(profile, shelves.GetPreferences(profile) with { Order = ShelfGameOrder.ReleaseYear });
        Assert.Equal(["Gamma", "Alpha", "Beta"], Titles("PlayStation"));
        shelves.SavePreferences(profile, shelves.GetPreferences(profile) with { Order = ShelfGameOrder.LastPlayed });
        Assert.Equal(["Beta", "Alpha", "Gamma"], Titles("PlayStation"));

        // Moving a game keeps every other shelf as it was and switches to the manual order.
        var rows = shelves.Rows(profile);
        shelves.MoveGame(profile, rows, ShelfStore.PlatformKey("playstation"), 2, 0);
        Assert.Equal(ShelfGameOrder.Manual, shelves.GetPreferences(profile).Order);
        Assert.Equal(["Gamma", "Beta", "Alpha"], Titles("PlayStation"));
        Assert.Equal(["Alpha", "Gamma"], Titles("Favoritos"));
        Assert.Throws<ArgumentOutOfRangeException>(() => shelves.MoveGame(profile, shelves.Rows(profile), ShelfStore.PlatformKey("Windows"), 0, 5));

        shelves.MoveRow(profile, shelves.Rows(profile), 3, 0);
        Assert.Equal(ShelfRowOrder.Manual, shelves.GetPreferences(profile).RowOrder);
        Assert.Equal(["Favoritos", "PlayStation", "Windows", "Carreras"], Names());
        // A new collection goes to the end of a manual order; a deleted one leaves no trace.
        database.UserCollections.Create(profile, "Nueva", null);
        Assert.Equal("Nueva", Names()[^1]);
        database.UserCollections.Delete(profile, favorites);
        Assert.Equal(["PlayStation", "Windows", "Carreras", "Nueva"], Names());

        // Turning a manual collection automatic forgets its games.
        long manual = database.UserCollections.Create(profile, "Mezcla", null);
        database.UserCollections.Add(profile, manual, games["Delta"]);
        database.UserCollections.Update(profile, manual, "Mezcla", new GameFilter { Platforms = ["Windows"] });
        database.UserCollections.Update(profile, manual, "Mezcla", null);
        Assert.Empty(shelves.Rows(profile).Single(row => row.Name == "Mezcla").Games);

        // Each profile keeps its own shelves.
        long other = database.Profiles.CreateAndActivate("Other", new(LauncherLanguage.English, LauncherInterface.Shelf, LauncherInterface.Shelf));
        Assert.Equal(["PlayStation", "Windows"], shelves.Rows(other).Select(row => row.Name).ToArray());
        Assert.Equal(ShelfPreferences.Default, shelves.GetPreferences(other));
    }

    [Fact]
    public void PreferencesValidateAndKeepTexturesUntilUnused()
    {
        var (database, profile, _) = Library();
        var shelves = database.Shelves;
        Assert.Throws<ArgumentException>(() => shelves.SavePreferences(profile, ShelfPreferences.Default with { LightIntensity = 9 }));
        Assert.Throws<ArgumentException>(() => shelves.SavePreferences(profile, ShelfPreferences.Default with { LightTemperature = 1000 }));
        Assert.Throws<ArgumentException>(() => shelves.SavePreferences(profile, ShelfPreferences.Default with { Walls = new("zzz", ShelfMaterial.Painted) }));
        Assert.Throws<ArgumentException>(() => shelves.SavePreferences(profile, ShelfPreferences.Default with { Floor = new("123456", ShelfMaterial.Wood, "missing.png") }));

        string image = Path.Combine(_temp.FullName, "wood.png");
        File.WriteAllBytes(image, Png());
        string texture = database.GridMedia.Import(image);
        var custom = ShelfPreferences.Default with
        {
            Zoom = ShelfZoom.Far, Furniture = new("#AABBCC", ShelfMaterial.Lacquer, texture), LightIntensity = 1.5f,
            LightTemperature = 3000, Shadows = false, DayCycle = ShelfDayCycle.Clock
        };
        shelves.SavePreferences(profile, custom);
        var stored = shelves.GetPreferences(profile);
        Assert.Equal(("aabbcc", texture, ShelfDayCycle.Clock, 3000), (stored.Furniture.Color, stored.Furniture.Texture, stored.DayCycle, stored.LightTemperature));
        Assert.Equal(0, database.GridMedia.PruneUnused());
        Assert.NotNull(database.GridMedia.PathOf(texture));
        shelves.SavePreferences(profile, stored with { Furniture = stored.Furniture with { Texture = null } });
        Assert.Null(database.GridMedia.PathOf(texture));
    }

    [Fact]
    public void DecorationsArePlacedClampedAndBackedUp()
    {
        var (database, profile, _) = Library();
        var shelves = database.Shelves;
        string gif = Path.Combine(_temp.FullName, "sticker.png");
        File.WriteAllBytes(gif, Png());
        long clock = shelves.AddDecoration(profile, GridWidgetKind.Clock, null, 120, 0.5f);
        long sticker = shelves.AddDecoration(profile, GridWidgetKind.Image, gif, -40, 3);
        Assert.Throws<ArgumentException>(() => shelves.AddDecoration(profile, GridWidgetKind.Image, null, 0, 0));
        Assert.Throws<ArgumentException>(() => shelves.AddDecoration(profile, GridWidgetKind.Clock, gif, 0, 0));
        var placed = shelves.Decorations(profile);
        Assert.Equal((0f, 1f), (placed.Single(item => item.Id == sticker).X, placed.Single(item => item.Id == sticker).Y));

        var moved = shelves.PlaceDecoration(profile, placed.Single(item => item.Id == clock) with { X = 900, Scale = 10, Rotation = 270 });
        Assert.Equal((900f, 4f, -90f), (moved.X, moved.Scale, moved.Rotation));
        Assert.Equal(moved, shelves.Decorations(profile).Single(item => item.Id == clock));
        Assert.Throws<KeyNotFoundException>(() => shelves.PlaceDecoration(profile, moved with { Id = 999 }));

        string backup = Path.Combine(_temp.FullName, "shelf" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        string media = placed.Single(item => item.Id == sticker).Media!;
        shelves.DeleteDecoration(profile, sticker);
        Assert.Null(database.GridMedia.PathOf(media));
        database.Backups.Restore(backup);
        Assert.Equal(2, shelves.Decorations(profile).Count);
        database.Backups.Reset();
        Assert.Empty(shelves.Decorations(profile));
    }

    [Fact]
    public void BulkAssignmentMatchesSingleAssignment()
    {
        var (database, profile, games) = Library();
        database.PhysicalFormats.Choose(games["Beta"], "dvd-case", new PhysicalDimensions(140, 200, 15));
        var all = database.Library.ListAll(profile);
        var bulk = database.PhysicalFormats.AssignMany(all);
        Assert.Equal(all.Count, bulk.Count);
        foreach (var game in all)
            Assert.Equal(database.PhysicalFormats.Assign(game), bulk[game.Id]);
        Assert.Equal((140f, DimensionSource.Custom), (bulk[games["Beta"]].Format.Width, bulk[games["Beta"]].Format.DimensionSource));
        Assert.Equal(2, bulk[games["Alpha"]].MediaCount);
    }

    [Fact]
    public void LayoutKeepsRealSizesAndSharesWidthAndHeight()
    {
        var (database, profile, games) = Library();
        // A Big Box among PlayStation jewel cases sets the common height; Windows gets the digital booklet.
        database.PhysicalFormats.Choose(games["Beta"], "pc-bigbox");
        var rows = database.Shelves.Rows(profile);
        var layout = ShelfLayout.Build(rows, database.PhysicalFormats.AssignMany(database.Library.ListAll(profile)));
        var playstation = layout.Lines[0];
        Assert.Equal(["Alpha", "Beta", "Gamma"], playstation.Slots.Select(slot => slot.Game.Title).ToArray());
        // Alpha has two discs: multi-disc jewel case, 24 mm thick, 142 mm deep.
        Assert.Equal((ShelfLayout.Margin, 24f, 125f, 142f), (playstation.Slots[0].X, playstation.Slots[0].Thickness, playstation.Slots[0].Height, playstation.Slots[0].Depth));
        Assert.Equal(ShelfLayout.Margin + 24 + ShelfLayout.Gap, playstation.Slots[1].X);
        Assert.Equal(24 + 55 + 10 + 2 * ShelfLayout.Gap, playstation.Length);
        Assert.Equal(225 + ShelfLayout.Clearance, layout.RowHeight);
        Assert.Equal(180 + ShelfLayout.BackSpace, layout.Depth);
        Assert.Equal(ShelfLayout.MinimumWidth, layout.Width);

        Assert.Equal(1, layout.SlotAt(0, playstation.Slots[1].Center));
        Assert.Equal(0, layout.SlotAt(0, playstation.Slots[0].X - 1));
        Assert.Equal(-1, layout.SlotAt(0, 5));
        Assert.Equal(-1, layout.SlotAt(0, 700));
        Assert.Equal((1, 2), layout.Visible(0, playstation.Slots[1].X + 1, 600));
        Assert.Equal((0, -1), layout.Visible(0, 600, 700));
        Assert.Equal(2, layout.Nearest(0, 600));
        // The Windows game gets the digital booklet, which stands face out at its real size.
        Assert.Equal((true, 100f, 150f, 1.2f), (layout.Lines[1].Slots[0].FaceOut, layout.Lines[1].Slots[0].Thickness,
            layout.Lines[1].Slots[0].Height, layout.Lines[1].Slots[0].Depth));
        Assert.Equal(0, layout.Nearest(1, 600));

        // A long row widens every shelf.
        var many = Enumerable.Range(0, 400).Select(index => new GameEntry(index + 1000, GameSource.Rom, "", $"Game {index}", "PlayStation", "")).ToArray();
        var wide = ShelfLayout.Build([new ShelfRow("x", "x", null, many)], many.ToDictionary(game => game.Id,
            game => new PhysicalAssignment(PhysicalFormats.Find("dvd-case")!, 1, false, PhysicalFormats.Find("dvd-case")!)));
        Assert.Equal(400 * 14 + 399 * ShelfLayout.Gap + 2 * ShelfLayout.Margin, wide.Width, 2);
        Assert.Equal((100, 106), wide.Visible(0, ShelfLayout.Margin + 100 * 16 + 1, ShelfLayout.Margin + 106 * 16 + 1));
    }

    [Fact]
    public void ReleaseYearsAreReadFromYearOrDate()
    {
        Assert.Equal(1998, ShelfStore.ReleaseYear(new GameDetails(ReleaseYear: "1998")));
        Assert.Equal(2004, ShelfStore.ReleaseYear(new GameDetails(ReleaseDate: "12/03/2004")));
        Assert.Null(ShelfStore.ReleaseYear(new GameDetails(ReleaseDate: "123456")));
        Assert.Null(ShelfStore.ReleaseYear(new GameDetails()));
    }

    private (LauncherDatabase Database, long Profile, Dictionary<string, long> Games) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Shelf, LauncherInterface.Shelf));
        string File(string name)
        {
            string path = Path.Combine(_temp.FullName, name);
            System.IO.File.WriteAllText(path, "game");
            return path;
        }
        database.Library.Import(new GameImport(GameSource.Rom, File("alpha.cue"), "PlayStation", Title: "Alpha"));
        database.Library.Import(new GameImport(GameSource.Rom, File("beta.cue"), "playstation", Title: "Beta"));
        database.Library.Import(new GameImport(GameSource.Rom, File("gamma.cue"), "PlayStation", Title: "Gamma"));
        database.Library.Import(new GameImport(GameSource.Windows, File("delta.exe"), "Windows", Title: "Delta"));
        var games = database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id);
        database.Metadata.SaveDetails(games["Alpha"], new GameDetails(ReleaseYear: "1999", DiscCount: "2"));
        database.Metadata.SaveDetails(games["Beta"], new GameDetails(ReleaseDate: "2001-05-02", Genre: "Racing"));
        database.Metadata.SaveDetails(games["Gamma"], new GameDetails(ReleaseYear: "1995"));
        var start = DateTimeOffset.Parse("2026-01-01T10:00:00Z", System.Globalization.CultureInfo.InvariantCulture);
        database.Sessions.Close(database.Sessions.Begin(profile, games["Alpha"], start));
        database.Sessions.Close(database.Sessions.Begin(profile, games["Beta"], start.AddHours(1)));
        return (database, profile, games);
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
