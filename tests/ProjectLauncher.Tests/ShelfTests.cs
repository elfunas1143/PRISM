using Microsoft.Data.Sqlite;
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
        Assert.True(database.UserCollections.Add(profile, favorites, games["Gamma"]));
        Assert.True(database.UserCollections.Add(profile, favorites, games["Alpha"]));
        Assert.False(database.UserCollections.Add(profile, favorites, games["Alpha"]));
        // A collection with a filter also takes games by hand, never one it already shows.
        Assert.False(database.UserCollections.Add(profile, automatic, games["Beta"]));
        Assert.True(database.UserCollections.Add(profile, automatic, games["Alpha"]));
        Assert.Throws<InvalidOperationException>(() => database.UserCollections.Add(profile, 9999, games["Alpha"]));
        Assert.Equal(["PlayStation", "Windows", "Carreras", "Favoritos"], Names());
        Assert.Equal(["Alpha", "Beta"], Titles("Carreras"));
        database.UserCollections.Remove(automatic, games["Alpha"]);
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

        // Giving a collection a filter keeps the games added by hand.
        long manual = database.UserCollections.Create(profile, "Mezcla", null);
        database.UserCollections.Add(profile, manual, games["Delta"]);
        database.UserCollections.Update(profile, manual, "Mezcla", new GameFilter { Platforms = ["Windows"] });
        database.UserCollections.Update(profile, manual, "Mezcla", null);
        Assert.Equal(["Delta"], Titles("Mezcla"));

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
        // R5: the automatic day and night cycle is retired; a stored Clock reads as the natural afternoon (Off).
        Assert.Equal(("aabbcc", texture, ShelfDayCycle.Off, 3000), (stored.Furniture.Color, stored.Furniture.Texture, stored.DayCycle, stored.LightTemperature));
        Assert.Equal(0, database.GridMedia.PruneUnused());
        Assert.NotNull(database.GridMedia.PathOf(texture));
        shelves.SavePreferences(profile, stored with { Furniture = stored.Furniture with { Texture = null } });
        Assert.Null(database.GridMedia.PathOf(texture));
    }

    [Fact]
    public void TheTelevisionUnitKeepsItsTextureWhenMediaIsPruned()
    {
        var (database, profile, _) = Library();
        string image = Path.Combine(_temp.FullName, "unit.png");
        File.WriteAllBytes(image, Png());
        string texture = database.GridMedia.Import(image);
        database.SaveVideoPreferences(profile, VideoPreferences.Default with { Stand = new("5c3d24", ShelfMaterial.Wood, texture) });
        Assert.Equal(0, database.GridMedia.PruneUnused());
        Assert.NotNull(database.GridMedia.PathOf(texture));
        database.SaveVideoPreferences(profile, VideoPreferences.Default);
        Assert.Equal(1, database.GridMedia.PruneUnused());
        Assert.Null(database.GridMedia.PathOf(texture));
    }

    [Fact]
    public void RoomPresetsApplyAndOldDefaultsBecomeTheNewRoom()
    {
        var (database, profile, _) = Library();
        var shelves = database.Shelves;
        // A new profile gets the collector's study with its dark wood bookcase.
        var fresh = shelves.GetPreferences(profile);
        Assert.Equal((ShelfRoomPresets.Default.Key, ShelfRoomPresets.Default.Furniture), (fresh.Preset, fresh.Furniture));
        Assert.True(ShelfRoomPresets.All.Count >= 3);
        Assert.Equal(ShelfRoomPresets.All.Count, ShelfRoomPresets.All.Select(item => item.Key).Distinct().Count());

        // Preferences saved before R5 on the old defaults take the new room; a chosen colour stays.
        var legacy = ShelfPreferences.Default with
        {
            Furniture = new("936344", ShelfMaterial.Wood), Walls = new("53483e", ShelfMaterial.Painted), Floor = new("112233", ShelfMaterial.Stone)
        };
        shelves.SavePreferences(profile, legacy);
        var upgraded = shelves.GetPreferences(profile);
        Assert.Equal((ShelfRoomPresets.Default.Furniture, ShelfRoomPresets.Default.Walls, "112233"), (upgraded.Furniture, upgraded.Walls, upgraded.Floor.Color));

        // A preset changes every surface and the light, and keeps the order and zoom.
        var night = ShelfRoomPresets.Find("night")!;
        shelves.SavePreferences(profile, (upgraded with { Zoom = ShelfZoom.Near }).WithPreset(night));
        var stored = shelves.GetPreferences(profile);
        Assert.Equal(("night", night.Rug, night.Trim, ShelfDayCycle.Night, ShelfZoom.Near), (stored.Preset, stored.Rug, stored.Trim, stored.DayCycle, stored.Zoom));
        Assert.Equal(ShelfRoomPresets.Default.Key, (stored with { Preset = "unknown" }).Validated().Preset);
        Assert.Throws<ArgumentException>(() => shelves.SavePreferences(profile, stored with { Rug = new("nope", ShelfMaterial.Fabric) }));
    }

    [Fact]
    public void DecorationsStayOnTheBaseAndShelvesKeepALogo()
    {
        var (database, profile, _) = Library();
        var shelves = database.Shelves;
        string image = Path.Combine(_temp.FullName, "poster.png");
        File.WriteAllBytes(image, Png());
        // 2026-12-17: every decoration goes on the base, never left of the shelf.
        long sticker = shelves.AddDecoration(profile, GridWidgetKind.Image, image, -900, 0.4f);
        var placed = shelves.Decorations(profile).Single(item => item.Id == sticker);
        Assert.Equal((ShelfDecorationPlace.Base, 0f), (placed.Place, placed.X));
        Assert.Equal(0f, shelves.PlaceDecoration(profile, placed with { X = -99999 }).X);

        string key = ShelfStore.PlatformKey("PlayStation");
        Assert.Null(shelves.Logo(key));
        shelves.SetLogo(key, image);
        string logo = shelves.Logo(key)!;
        Assert.Equal(logo, shelves.Logos()[key]);
        Assert.NotNull(database.GridMedia.PathOf(logo));
        Assert.Equal(0, database.GridMedia.PruneUnused());
        Assert.Throws<ArgumentException>(() => shelves.SetLogo(" ", image));

        string backup = Path.Combine(_temp.FullName, "logos" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        shelves.SetLogo(key, null);
        Assert.Null(shelves.Logo(key));
        database.Backups.Restore(backup);
        Assert.Equal(logo, shelves.Logo(key));
        database.Backups.Reset();
        Assert.Empty(shelves.Logos());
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
    public void ImageDecorationsKeepTheirFinishSizeAndImage()
    {
        var (database, profile, _) = Library();
        var shelves = database.Shelves;
        string first = Path.Combine(_temp.FullName, "first.png"), second = Path.Combine(_temp.FullName, "second.png");
        File.WriteAllBytes(first, Png());
        File.WriteAllBytes(second, [.. Png(), 0]);
        string stored = database.GridMedia.Import(first);
        long sticker = shelves.AddStoredDecoration(profile, GridWidgetKind.Image, stored, 300, 0.5f, ShelfDecorationFinish.Sticker, 1.5f);
        long clock = shelves.AddStoredDecoration(profile, GridWidgetKind.Clock, null, 100, 0.5f, ShelfDecorationFinish.Framed, 0.7f);
        Assert.Throws<FileNotFoundException>(() => shelves.AddStoredDecoration(profile, GridWidgetKind.Image, "missing.png", 0, 0));
        var placed = shelves.Decorations(profile);
        Assert.Equal((ShelfDecorationFinish.Sticker, 1.5f), (placed.Single(item => item.Id == sticker).Finish, placed.Single(item => item.Id == sticker).Scale));
        // A widget has no finish.
        Assert.Equal((ShelfDecorationFinish.Plain, 0.7f), (placed.Single(item => item.Id == clock).Finish, placed.Single(item => item.Id == clock).Scale));

        // Changing the image removes the one no longer used; the position stays.
        string replacement = database.GridMedia.Import(second);
        var updated = shelves.UpdateDecoration(profile, sticker, replacement, ShelfDecorationFinish.Framed, 9);
        Assert.Equal((replacement, ShelfDecorationFinish.Framed, 4f, 300f), (updated.Media, updated.Finish, updated.Scale, updated.X));
        Assert.Equal(updated, shelves.Decorations(profile).Single(item => item.Id == sticker));
        Assert.Null(database.GridMedia.PathOf(stored));
        Assert.Equal(replacement, shelves.UpdateDecoration(profile, sticker, null, ShelfDecorationFinish.Plain, 1).Media);
        Assert.Throws<ArgumentException>(() => shelves.UpdateDecoration(profile, clock, replacement, ShelfDecorationFinish.Plain, 1));
        Assert.Throws<KeyNotFoundException>(() => shelves.UpdateDecoration(profile, 999, null, ShelfDecorationFinish.Plain, 1));

        // 2026-12-17: posters hang on the wall again, left of the shelf too, and can move to the base.
        long poster = shelves.AddStoredDecoration(profile, GridWidgetKind.Image, replacement, -1500, 0.8f, ShelfDecorationFinish.Framed, 1, ShelfDecorationPlace.Wall);
        var hung = shelves.Decorations(profile).Single(item => item.Id == poster);
        Assert.Equal((ShelfDecorationPlace.Wall, -1500f), (hung.Place, hung.X));
        var down = shelves.PlaceDecoration(profile, hung with { Place = ShelfDecorationPlace.Base });
        Assert.Equal((ShelfDecorationPlace.Base, 0f), (down.Place, down.X));
        Assert.Equal(down, shelves.Decorations(profile).Single(item => item.Id == poster));

        // 2026-12-17: a clock goes only where its model makes sense, and keeps its face.
        long alarm = shelves.AddStoredDecoration(profile, GridWidgetKind.Clock, null, 300, 0.5f, place: ShelfDecorationPlace.Base,
            clock: new ShelfClock { Digital = new GridClock { Use24Hour = true, ShowSeconds = true } });
        var standing = shelves.Decorations(profile).Single(item => item.Id == alarm);
        Assert.Equal((ShelfDecorationPlace.Top, ShelfClockModel.Alarm, true, true),
            (standing.Place, standing.Clock?.Model, standing.Clock?.Digital.Use24Hour, standing.Clock?.Digital.ShowSeconds));
        Assert.Equal(GridClockStyle.Led, standing.Clock!.Face.Style);
        Assert.Throws<ArgumentException>(() => shelves.PlaceDecoration(profile, standing with { Place = ShelfDecorationPlace.Base }));
        Assert.Throws<ArgumentException>(() => shelves.UpdateDecoration(profile, poster, null, ShelfDecorationFinish.Plain, 1, new ShelfClock()));
        var hanging = shelves.UpdateDecoration(profile, alarm, null, ShelfDecorationFinish.Plain, 1,
            standing.Clock with { Model = ShelfClockModel.Wall, Analog = new GridAnalogClock { Style = GridAnalogStyle.Retro } });
        Assert.Equal((ShelfDecorationPlace.Wall, GridAnalogStyle.Retro), (hanging.Place, hanging.Clock?.Analog.Style));
        Assert.Equal(hanging, shelves.Decorations(profile).Single(item => item.Id == alarm));
        Assert.Equal([ShelfDecorationPlace.Wall], ShelfStore.Places(GridWidgetKind.Clock, hanging.Clock));

        // 2026-12-17: the last game and the time played also go only where their model makes sense.
        long last = shelves.AddStoredDecoration(profile, GridWidgetKind.LastGame, null, 100, 0.5f, place: ShelfDecorationPlace.Wall);
        Assert.Equal((ShelfDecorationPlace.Base, ShelfLastGameModel.Plaque),
            (shelves.Decorations(profile).Single(item => item.Id == last).Place, shelves.Decorations(profile).Single(item => item.Id == last).Look?.LastGame));
        var stand = shelves.UpdateDecoration(profile, last, null, ShelfDecorationFinish.Plain, 1, look: new ShelfWidgetLook { LastGame = ShelfLastGameModel.Stand, Count = 7 });
        Assert.Equal((ShelfDecorationPlace.Top, ShelfWidgetLook.MaxGames), (stand.Place, stand.Look!.Count));
        long counter = shelves.AddStoredDecoration(profile, GridWidgetKind.PlayTime, null, 100, 0.5f,
            look: new ShelfWidgetLook { PlayTime = ShelfPlayTimeModel.Newspaper, Counter = new GridPlayTime { Period = PlayTimePeriod.Week, Format = PlayTimeFormat.Hours } });
        var paper = shelves.Decorations(profile).Single(item => item.Id == counter);
        Assert.Equal((ShelfDecorationPlace.Wall, PlayTimeStyle.Newspaper, PlayTimePeriod.Week), (paper.Place, paper.Look!.Face.Style, paper.Look.Counter.Period));
        Assert.Throws<ArgumentException>(() => shelves.PlaceDecoration(profile, paper with { Place = ShelfDecorationPlace.Base }));
        Assert.Throws<ArgumentException>(() => shelves.UpdateDecoration(profile, alarm, null, ShelfDecorationFinish.Plain, 1, look: new ShelfWidgetLook()));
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
        // A Big Box among PlayStation jewel cases sets the common height.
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
        // PC games default to a DVD case. An explicitly chosen booklet stands face out.
        var dvd = layout.Lines[1].Slots[0];
        Assert.Equal((false, 14f, 190f, 135f), (dvd.FaceOut, dvd.Thickness, dvd.Height, dvd.Depth));
        database.PhysicalFormats.Choose(games["Delta"], PhysicalFormats.PcFormatKey(PcPresentation.Booklet));
        layout = ShelfLayout.Build(rows, database.PhysicalFormats.AssignMany(database.Library.ListAll(profile)));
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

    [Fact]
    public void PostersThatHungOnTheWallMoveToTheBase()
    {
        string path = Path.Combine(_temp.FullName, "wall.sqlite");
        long profile = new LauncherDatabase(path).Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Shelf, LauncherInterface.Shelf));
        // A poster left of the shelf, as the wall allowed before 2026-12-17, in the schema before the last migration.
        using (var connection = new SqliteConnection($"Data Source={path};Pooling=False;Foreign Keys=True"))
        {
            connection.Open();
            using var command = new SqliteCommand($"""
                DROP TABLE shelf_decorations;
                CREATE TABLE shelf_decorations (
                    id INTEGER PRIMARY KEY,
                    profile_id INTEGER NOT NULL REFERENCES profiles(id) ON DELETE CASCADE,
                    kind INTEGER NOT NULL CHECK(kind BETWEEN 1 AND 4),
                    media TEXT,
                    x REAL NOT NULL CHECK(x BETWEEN -2000 AND 100000),
                    y REAL NOT NULL CHECK(y BETWEEN 0 AND 1),
                    scale REAL NOT NULL CHECK(scale BETWEEN 0.25 AND 4),
                    rotation REAL NOT NULL CHECK(rotation BETWEEN -180 AND 180),
                    place INTEGER NOT NULL DEFAULT 0 CHECK(place IN (0, 1)),
                    CHECK((kind = 4) = (media IS NOT NULL)),
                    CHECK(place = 1 OR x >= 0)
                );
                INSERT INTO shelf_decorations(profile_id, kind, media, x, y, scale, rotation, place) VALUES({profile}, {(int)GridWidgetKind.Clock}, NULL, -900, 0.4, 1, 0, 1);
                ALTER TABLE profiles DROP COLUMN spiral_tutorial;
                DROP TABLE spiral_preferences;
                ALTER TABLE profiles DROP COLUMN interface_all;
                ALTER TABLE profiles DROP COLUMN interface_first;
                ALTER TABLE profiles DROP COLUMN wii_tutorial;
                DROP TABLE wii_preferences;
                DROP TABLE wii_channels;
                DROP TABLE wii_notes;
                ALTER TABLE profiles DROP COLUMN interface_every;
                ALTER TABLE profiles DROP COLUMN interface_lead;
                DROP TABLE console_preferences;
                DROP TABLE console_tutorials;
                ALTER TABLE profiles DROP COLUMN intros;
                ALTER TABLE profiles DROP COLUMN interface_set;
                ALTER TABLE profiles DROP COLUMN interface_startup;
                ALTER TABLE profiles DROP COLUMN panel_tutorial;
                DROP TABLE panel_preferences;
                DROP TABLE game_theme_streams;
                DROP TABLE vinyl_search_settings;
                DROP TABLE vinyl_search_usage;
                ALTER TABLE grid_widgets DROP COLUMN look;
                PRAGMA user_version = {LauncherDatabase.SchemaVersion - 13};
                """, connection);
            command.ExecuteNonQuery();
        }
        var decoration = new LauncherDatabase(path).Shelves.Decorations(profile).Single();
        // That poster was a clock: since the clocks of the evening it stands on top of the bookcase as an alarm clock.
        Assert.Equal((ShelfDecorationPlace.Top, 0f, 0.4f, ShelfDecorationFinish.Plain, ShelfClockModel.Alarm),
            (decoration.Place, decoration.X, decoration.Y, decoration.Finish, decoration.Clock?.Model));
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
