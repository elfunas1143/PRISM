using Microsoft.Data.Sqlite;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

/// <summary>R3: the data behind the redesigned Grid.</summary>
public sealed class GridRedesignTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-grid-r3-test-");

    private string DatabasePath => Path.Combine(_temp.FullName, "launcher.sqlite");

    [Fact]
    public void PlayTimeClipsObservedSessionsToLocalPeriodsAndFiltersByGameAndProfile()
    {
        var database = new LauncherDatabase(DatabasePath);
        var settings = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid);
        long profile = database.Profiles.CreateAndActivate("Main", settings);
        long other = database.Profiles.CreateAndActivate("Other", settings);
        foreach (string title in new[] { "First", "Second", "Unplayed" })
        {
            string path = Path.Combine(_temp.FullName, title + ".exe");
            File.WriteAllBytes(path, []);
            database.Library.Import(new GameImport(GameSource.Windows, path, "Windows", Title: title));
        }
        var games = database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id);
        var zone = TimeZoneInfo.CreateCustomTimeZone("Playtime test", TimeSpan.FromHours(-6), "Playtime", "Playtime");
        var now = DateTimeOffset.Parse("2026-12-07T12:00:00-06:00", System.Globalization.CultureInfo.InvariantCulture);
        void Log(long owner, string game, DateTimeOffset start, TimeSpan duration)
        {
            long session = database.Sessions.Begin(owner, games[game], start);
            database.Sessions.Observe(session, new SessionObservation(start, start + duration));
            database.Sessions.Close(session);
        }
        Log(profile, "First", new DateTimeOffset(now.Date, now.Offset).AddHours(-1), TimeSpan.FromHours(2));
        // An unmeasured launch contributes zero seconds.
        database.Sessions.Close(database.Sessions.Begin(profile, games["First"], now.AddHours(-1)));
        Log(profile, "Second", now.AddHours(-2), TimeSpan.FromMinutes(35));
        Log(profile, "First", now.AddDays(-2), TimeSpan.FromHours(3));
        Log(profile, "First", now.AddDays(-15), TimeSpan.FromHours(4));
        Log(profile, "First", now.AddYears(-1), TimeSpan.FromHours(5));
        Log(other, "First", now.AddHours(-4), TimeSpan.FromHours(2));
        var general = new GridPlayTime();
        TimeSpan Read(GridPlayTime options) => database.Sessions.ObservedPlayTime(profile, options, now, zone);
        Assert.Equal(TimeSpan.FromMinutes(95), Read(general with { Period = PlayTimePeriod.Today }));
        Assert.Equal(TimeSpan.FromMinutes(95), Read(general with { Period = PlayTimePeriod.Week }));
        Assert.Equal(TimeSpan.FromMinutes(335), Read(general with { Period = PlayTimePeriod.Month }));
        Assert.Equal(TimeSpan.FromMinutes(575), Read(general with { Period = PlayTimePeriod.Year }));
        Assert.Equal(TimeSpan.FromMinutes(875), Read(general));
        Assert.Equal(TimeSpan.FromHours(14), Read(general with { Specific = true, GameId = games["First"] }));
        Assert.Equal(TimeSpan.Zero, Read(general with { Specific = true, GameId = games["Unplayed"] }));
        Assert.Equal(TimeSpan.Zero, Read(general with { Specific = true }));
        Assert.Equal("12345h 06m 07s",
            (general with { Format = PlayTimeFormat.Seconds }).Digits(new TimeSpan(0, 12345, 6, 7), true));
    }

    [Fact]
    public void PlayTimeKeepsSeparateInstancesAndTheSettingsOfEachStyle()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main",
            new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        var layouts = database.GridLayouts;
        long first = layouts.CreateWidget(profile, GridWidgetKind.PlayTime);
        long second = layouts.CreateWidget(profile, GridWidgetKind.PlayTime, playTime: new GridPlayTime { Period = PlayTimePeriod.Month });
        var mechanical = new GridPlayTime { Specific = true, GameId = 27, Period = PlayTimePeriod.Today, ShowImage = false }
            .Set("minute", "223344");
        var led = (mechanical with { Style = PlayTimeStyle.Led }).Set("ink", "aa1122");
        layouts.UpdateWidget(profile, first, null, null, playTime: led);
        layouts.ResizeWidget(profile, first, 2, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.ResizeWidget(profile, first, 2, 2));
        var saved = new LauncherDatabase(DatabasePath).GridLayouts.Widgets(profile);
        var widget = saved.Single(item => item.Id == first);
        Assert.Equal((2, 1), (widget.Width, widget.Height));
        var options = Assert.IsType<GridPlayTime>(widget.PlayTime);
        Assert.Equal((PlayTimeStyle.Led, PlayTimePeriod.Today, true, false, 27L),
            (options.Style, options.Period, options.Specific, options.ShowImage, options.GameId!.Value));
        Assert.Equal("aa1122", options.Colour("ink", "ffffff"));
        Assert.Equal("ffffff", options.ResetStyle().Colour("ink", "ffffff"));
        Assert.Equal("223344", (options.ResetStyle() with { Style = PlayTimeStyle.Mechanical }).Colour("minute", "ffffff"));
        Assert.Equal(PlayTimePeriod.Month, saved.Single(item => item.Id == second).PlayTime!.Period);
    }

    [Fact]
    public void WidgetLooksAreValidatedSavedAndKeptWhenOtherSettingsChange()
    {
        var database = new LauncherDatabase(DatabasePath);
        var settings = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid);
        long profile = database.Profiles.CreateAndActivate("Main", settings);
        var look = new GridWidgetLook { Style = 3 }.With("filter", "2");
        long random = database.GridLayouts.CreateWidget(profile, GridWidgetKind.RandomGame, look: look);
        long last = database.GridLayouts.CreateWidget(profile, GridWidgetKind.LastGame, look: new GridWidgetLook { Style = 99 });
        var widgets = database.GridLayouts.Widgets(profile).ToDictionary(widget => widget.Id);
        Assert.Equal(3, widgets[random].Look?.Style);
        Assert.Equal(2, widgets[random].Look?.Choice("filter", 0, 4));
        // A style beyond the designs of the widget stays within them.
        Assert.Equal(GridWidgetLook.Count(GridWidgetKind.LastGame) - 1, widgets[last].Look?.Style);
        database.GridLayouts.UpdateWidget(profile, random, null, null);
        Assert.Equal(3, database.GridLayouts.Widgets(profile).Single(widget => widget.Id == random).Look?.Style);
        // Clocks and play time keep their own settings, never a look.
        Assert.False(GridWidgetLook.Supports(GridWidgetKind.Clock));
        Assert.False(GridWidgetLook.Supports(GridWidgetKind.PlayTime));
        Assert.Equal([(1, 1), (2, 1), (2, 2), (3, 2)], GridWidget.Sizes(GridWidgetKind.Image));
        Assert.Equal([(1, 1), (2, 1)], GridWidget.Sizes(GridWidgetKind.Music));
    }

    [Fact]
    public void AWriteWaitsForAReaderOnAnotherThreadInsteadOfFailing()
    {
        // The Grid reads artwork on worker threads while the interface writes; a folder created during a read used to
        // fail with "database is locked" (INSERT … RETURNING commits while its statement is reset).
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main",
            new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        using var reader = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        reader.Open();
        using var read = reader.BeginTransaction(deferred: true);
        using (var query = new SqliteCommand("SELECT count(*) FROM games;", reader, read))
            query.ExecuteScalar();
        var release = Task.Run(async () =>
        {
            await Task.Delay(400);
            read.Commit();
        });
        long folder = database.GridLayouts.CreateFolder(profile, "Folder", null, GridFolderOpen.Window);
        release.GetAwaiter().GetResult();
        Assert.Contains(database.GridLayouts.Folders(profile), item => item.Id == folder);
    }

    [Fact]
    public void Schema35MigrationPreservesRowsWrittenAt34()
    {
        long profile;
        long game;
        long folder;
        long widget;
        {
            // Build at 34 through SQL only, so the rows exist before the R3 migration runs.
            using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False;Foreign Keys=True");
            connection.Open();
            using (var transaction = connection.BeginTransaction(deferred: false))
            {
                LauncherDatabase.Migrate(connection, transaction, 34);
                transaction.Commit();
            }
        }
        {
            // The stores need the current schema, so the rows are written with plain SQL that matches schema 34.
            using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False;Foreign Keys=True");
            connection.Open();
            profile = Insert(connection, "INSERT INTO profiles(name, language, interfaces, startup) VALUES('Main', 1, 7, 1) RETURNING id;");
            game = Insert(connection, "INSERT INTO games(source, location, location_key, title, title_key, platform, platform_key, edition, edition_key) VALUES(1, 'C:/g.exe', 'c:/g.exe', 'Game', 'game', 'Windows', 'windows', '', '') RETURNING id;");
            folder = Insert(connection, $"INSERT INTO grid_folders(profile_id, name, automatic, filter, full_screen) VALUES({profile}, 'Full', 0, NULL, 1) RETURNING id;");
            widget = Insert(connection, $"INSERT INTO grid_widgets(profile_id, kind, media) VALUES({profile}, 1, NULL) RETURNING id;");
            Execute(connection, $"""
                INSERT INTO grid_cells(profile_id, slot, game_id) VALUES({profile}, 3, {game});
                INSERT INTO grid_cells(profile_id, slot, folder_id) VALUES({profile}, 0, {folder});
                INSERT INTO grid_cells(profile_id, slot, widget_id) VALUES({profile}, 1, {widget});
                """);
            Execute(connection, "INSERT INTO grid_preferences(profile_id, collection, navigation, tile_size) VALUES(" + profile + ", '{}', 1, 2);");
        }
        var database = new LauncherDatabase(DatabasePath);
        Assert.Equal(LauncherDatabase.SchemaVersion, Version());
        var preferences = database.Collections.GetGridPreferences(profile);
        Assert.Equal((GridNavigation.Horizontal, GridTileSize.Large), (preferences.Navigation, preferences.TileSize));
        Assert.Equal(GridAppearance.Default, preferences.Appearance);
        var savedFolder = Assert.Single(database.GridLayouts.Folders(profile));
        Assert.Equal((GridFolderOpen.FullScreen, GridFolderLook.Thumbnails), (savedFolder.Open, savedFolder.Look));
        var savedWidget = Assert.Single(database.GridLayouts.Widgets(profile));
        Assert.Equal((widget, GridWidgetKind.Clock, 1, 1), (savedWidget.Id, savedWidget.Kind, savedWidget.Width, savedWidget.Height));
        Assert.Null(savedWidget.Clock); // Existing clocks use the original face and locale's time format.
        var layout = database.GridLayouts.Arrange(profile, database.Library.ListAll(profile));
        Assert.Equal(folder, layout[0]?.Folder?.Id);
        Assert.Equal(widget, layout[1]?.Widget?.Id);
        Assert.Null(layout[2]);
        Assert.Equal(game, layout[3]?.Game?.Id);
        using var check = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        check.Open();
        using var integrity = check.CreateCommand();
        integrity.CommandText = "PRAGMA integrity_check;";
        Assert.Equal("ok", integrity.ExecuteScalar());
        integrity.CommandText = "PRAGMA foreign_key_check;";
        using var reader = integrity.ExecuteReader();
        Assert.False(reader.Read());
    }

    [Fact]
    public void AppearanceIsValidatedSavedAndKeptPerProfile()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        long other = database.Profiles.CreateAndActivate("Other", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid));
        var appearance = new GridAppearance
        {
            Distribution = GridDistribution.Full, PresentationHeight = 90, Background = GridBackgroundKind.Gradient, Color = "#ABCDEF",
            Color2 = "nope", ImageMode = GridBackgroundImage.Custom, BackgroundImage = "../escape.png", IconStyle = GridIconStyle.Logo,
            FolderOpen = GridFolderOpen.FullScreen, Sounds = false, Dots = false, ShowCases = false
        };
        foreach (var size in GridTileSizes.Ordered)
        {
            database.Collections.SaveGridPreferences(profile, new GridPreferences(GameFilter.All, GridNavigation.Vertical, size) { Appearance = appearance });
            Assert.Equal(size, database.Collections.GetGridPreferences(profile).TileSize);
        }
        var saved = database.Collections.GetGridPreferences(profile).Appearance;
        Assert.Equal(GridDistribution.Full, saved.Distribution);
        Assert.Equal(GridAppearance.MaximumPresentation, saved.PresentationHeight);
        Assert.False(saved.ShowCases);
        Assert.True(GridAppearance.FromJson("{\"PresentationHeight\":50}").ShowCases);
        // An image that is not a managed file is no image at all.
        Assert.Equal(("abcdef", "dfe6f1", GridBackgroundImage.None, null), (saved.Color, saved.Color2, saved.ImageMode, saved.BackgroundImage));
        Assert.Equal((GridIconStyle.Logo, GridFolderOpen.FullScreen, false, false), (saved.IconStyle, saved.FolderOpen, saved.Sounds, saved.Dots));
        Assert.Equal(GridAppearance.Default, database.Collections.GetGridPreferences(other).Appearance);
        Assert.Equal(GridAppearance.Default, GridAppearance.FromJson("{ not json"));
        Assert.Equal(GridDistribution.Presentation, GridAppearance.FromJson("{\"Distribution\":\"Unknown\"}").Distribution);
        Assert.True(GridTileSizes.Ordered.Select(GridTileSizes.NominalSide).SequenceEqual(GridTileSizes.Ordered.Select(GridTileSizes.NominalSide).Order()));
    }

    [Fact]
    public void AppearanceSavedBefore20261215IsReadWithItsImageAndWithoutTheRemovedOptions()
    {
        string media = new string('a', 64) + ".png";
        // The game's image was a kind of background over a theme; the logo background and trailers are gone.
        var game = GridAppearance.FromJson("""
            {"Background":"Game","Color":"1e2a45","Color2":"0c111f","LogoBackground":{"Kind":"Solid","Color":"112233"},"Trailer":"Window"}
            """);
        Assert.Equal((GridBackgroundKind.Theme, GridBackgroundImage.Game, "1e2a45"), (game.Background, game.ImageMode, game.Color));
        var custom = GridAppearance.FromJson($$"""{"Background":"Image","Color":"123456","Color2":"654321","BackgroundImage":"{{media}}"}""");
        Assert.Equal((GridBackgroundKind.Gradient, GridBackgroundImage.Custom, media), (custom.Background, custom.ImageMode, custom.BackgroundImage));
        // A theme with colours that are not a theme falls back to the first one; free colours stay with a gradient.
        Assert.Equal(GridThemes.All[0].First, GridAppearance.FromJson("""{"Background":"Theme","Color":"123456"}""").Color);
        Assert.Equal("123456", GridAppearance.FromJson("""{"Background":"Solid","Color":"123456"}""").Color);
        Assert.Equal(GridBackgroundKind.Theme, GridAppearance.Default.Background);
    }

    [Fact]
    public void AutomaticFoldersBecomeManualWithTheGamesTheyShowAndTheOldFilterBecomesANamedCollection()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        long Add(string title, string platform)
        {
            string path = Path.Combine(_temp.FullName, title + ".cue");
            File.WriteAllText(path, "");
            database.Library.Import(new GameImport(GameSource.Rom, path, platform, Title: title));
            return database.Library.ListAll(profile).Single(game => game.Title == title).Id;
        }
        long alpha = Add("Alpha", "PlayStation"), beta = Add("Beta", "PlayStation"), gamma = Add("Gamma", "Windows");
        var layouts = database.GridLayouts;
        long manual = layouts.CreateFolder(profile, "Mine", null, GridFolderOpen.Window);
        layouts.AddToFolder(profile, manual, alpha);
        long automatic = layouts.CreateFolder(profile, "PlayStation", new GameFilter { Platforms = ["PlayStation"] }, GridFolderOpen.Window);
        Assert.Equal(1, layouts.ConvertAutomaticFolders(profile));
        Assert.Equal(0, layouts.ConvertAutomaticFolders(profile));
        var converted = layouts.Folders(profile).Single(folder => folder.Id == automatic);
        Assert.False(converted.Automatic);
        // Alpha stays in the folder it was put in; Beta goes into the converted folder and leaves the main layout.
        Assert.Equal([beta], layouts.FolderGames(profile, converted).Select(game => game.Id));
        Assert.Equal(["Mine", "PlayStation", "Gamma"], layouts.Arrange(profile, database.Library.ListAll(profile)).Select(item => item?.Title));

        database.Collections.SaveGridPreferences(profile, new GridPreferences(new GameFilter { Platforms = ["Windows"] }));
        database.UserCollections.Create(profile, "Colección de la Cuadrícula", null);
        Assert.True(database.Collections.AdoptGridFilter(profile, "Colección de la Cuadrícula"));
        Assert.False(database.Collections.AdoptGridFilter(profile, "Colección de la Cuadrícula"));
        var preferences = database.Collections.GetGridPreferences(profile);
        Assert.True(preferences.Collection.IsEmpty);
        var adopted = database.UserCollections.Get(profile, preferences.CollectionId!.Value)!;
        Assert.Equal("Colección de la Cuadrícula 2", adopted.Name);
        Assert.Equal([gamma], database.UserCollections.Games(profile, adopted).Select(game => game.Id));
        // A deleted collection leaves the Grid showing every game.
        database.UserCollections.Delete(profile, adopted.Id);
        Assert.Null(database.Collections.GetGridPreferences(profile).CollectionId);
    }

    [Fact]
    public void PlanKeepsGapsAndPushesItemsAroundWideWidgets()
    {
        // Slots: wide widget (2×2), game, gap, game; four columns.
        (int, int)?[] spans = [(2, 2), (1, 1), null, (1, 1), (1, 1), (1, 1)];
        var plan = new GridPlan(spans, 4, horizontal: false);
        Assert.Equal(new GridRect(0, 0, 2, 2), plan.Rects[0]);
        // Slot 1 falls on the widget: it and every later item move forward by the same amount, so the gap that
        // followed it is taken. Once saved as placed (SavePlaced) the cells are kept exactly.
        Assert.Equal(new GridRect(2, 0, 1, 1), plan.Rects[1]);
        Assert.Equal(new GridRect(2, 1, 1, 1), plan.Rects[2]);
        Assert.Equal(new GridRect(3, 1, 1, 1), plan.Rects[3]);
        Assert.Equal(new GridRect(0, 2, 1, 1), plan.Rects[4]);
        Assert.Equal(3, plan.Lines);
        Assert.Equal(0, plan.ItemAt(1, 1));
        Assert.Equal(-1, plan.ItemAt(3, 0));
        var exact = new GridPlan([(2, 2), null, (1, 1), null, null, null, (1, 1)], 4, horizontal: false);
        Assert.Equal(new GridRect(2, 0, 1, 1), exact.Rects[1]);
        Assert.Equal(new GridRect(2, 1, 1, 1), exact.Rects[2]);

        // A widget wider than what is left of the row moves to the next row.
        var wrapped = new GridPlan([(1, 1), (1, 1), (1, 1), (2, 1)], 4, horizontal: false);
        Assert.Equal(new GridRect(0, 1, 2, 1), wrapped.Rects[3]);

        // Horizontal: lines are columns; a 2×1 widget spans two columns of one row.
        var horizontal = new GridPlan([(2, 1), (1, 1), (1, 1)], 2, horizontal: true);
        Assert.Equal(new GridRect(0, 0, 2, 1), horizontal.Rects[0]);
        Assert.Equal(new GridRect(0, 1, 1, 1), horizontal.Rects[1]);
        Assert.Equal(new GridRect(1, 1, 1, 1), horizontal.Rects[2]);

        // Pages: a 2-row widget never splits across pages.
        var pages = new GridPlan([(1, 1), (1, 1), (1, 1), (1, 1), (2, 2)], 2, horizontal: false, pageLines: 3);
        Assert.Equal(new GridRect(0, 3, 2, 2), pages.Rects[4]);
        Assert.Equal(2, pages.Pages);
        Assert.Equal(1, pages.PageOf(pages.Rects[4]));
    }

    [Fact]
    public void NavigationSkipsGapsAndHandlesWideItems()
    {
        var plan = new GridPlan([(1, 1), null, (1, 1), (1, 1), (2, 2), (1, 1)], 3, horizontal: false);
        var rects = plan.Rects;
        // Row 0: item0 at 0, gap, item1 at 2. Right from item0 skips the gap.
        Assert.Equal(1, GridPlan.Neighbor(rects[0], GridDirection.Right, rects));
        Assert.Equal(-1, GridPlan.Neighbor(rects[1], GridDirection.Right, rects));
        // Down from item0 reaches the row below; up from the wide widget returns to the nearest above.
        int down = GridPlan.Neighbor(rects[0], GridDirection.Down, rects);
        Assert.Equal(1, rects[down].Y);
        Assert.Equal(-1, GridPlan.Neighbor(rects[0], GridDirection.Up, rects));
        Assert.Equal(-1, GridPlan.Neighbor(rects[0], GridDirection.Left, rects));
        int wide = rects.ToList().FindIndex(rect => rect.Width == 2);
        Assert.True(GridPlan.Neighbor(rects[wide], GridDirection.Up, rects) >= 0);
    }

    [Fact]
    public void WidgetsResizeOnlyToTheirSizesAndShortcutsNeedATarget()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        var layouts = database.GridLayouts;
        long clock = layouts.CreateWidget(profile, GridWidgetKind.Clock);
        layouts.ResizeWidget(profile, clock, 2, 1);
        Assert.Equal((2, 1), layouts.Widgets(profile).Single().Width is var w ? (w, layouts.Widgets(profile).Single().Height) : default);
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.ResizeWidget(profile, clock, 3, 2));
        Assert.Throws<ArgumentException>(() => layouts.CreateWidget(profile, GridWidgetKind.App));
        long app = layouts.CreateWidget(profile, GridWidgetKind.App, target: "app:7");
        long music = layouts.CreateWidget(profile, GridWidgetKind.Music, target: "playlist:3");
        var widgets = layouts.Widgets(profile).ToDictionary(widget => widget.Id);
        Assert.Equal(7, widgets[app].TargetId("app"));
        Assert.Equal(3, widgets[music].TargetId("playlist"));
        Assert.Null(widgets[music].TargetId("album"));
    }

    [Fact]
    public void DigitalClockSettingsRoundTripAndAnalogClocksAreIndependent()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        var layouts = database.GridLayouts;
        var settings = new GridClock
        {
            Style = GridClockStyle.Circular, Use24Hour = false, ShowSeconds = true, CircularLight = true, RingColor = "a012cd",
            DefaultColor = "123456", HideDefaultDate = true, MinimalDark = true, HideMinimalDate = true,
            VerticalBackground = "111111", VerticalInk = "ffccee", Typeface = GridClockTypeface.Serif
        };
        long digital = layouts.CreateWidget(profile, GridWidgetKind.Clock, clock: settings);
        long analog = layouts.CreateWidget(profile, GridWidgetKind.AnalogClock);
        Assert.Throws<ArgumentException>(() => layouts.UpdateWidget(profile, analog, null, null, settings));
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.ResizeWidget(profile, analog, 2, 2));
        layouts.ResizeWidget(profile, analog, 2, 1);
        Assert.Equal(settings, layouts.Widgets(profile).Single(widget => widget.Id == digital).Clock);

        var vertical = settings with { Style = GridClockStyle.Vertical, Use24Hour = true };
        layouts.UpdateWidget(profile, digital, null, null, vertical);
        layouts.UpdateWidget(profile, digital, null, null);
        var widgets = new LauncherDatabase(DatabasePath).GridLayouts.Widgets(profile);
        Assert.Equal(vertical, widgets.Single(widget => widget.Id == digital).Clock);
        Assert.Equal(new GridWidget(analog, GridWidgetKind.AnalogClock, null, 2, 1), widgets.Single(widget => widget.Id == analog));
        var culture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        var night = new DateTime(2026, 12, 16, 23, 4, 9);
        Assert.Equal("11:04:09", settings.Digits(night, culture));
        Assert.Equal("PM", settings.Period(night, culture));
        Assert.Equal("23:04", vertical.Digits(night, culture));
        Assert.Equal("", vertical.Period(night, culture));
        Assert.Equal("12:04:09", settings.Digits(night.AddHours(1), culture));
        var reset = settings.ResetStyle();
        Assert.Equal(settings with { RingColor = new GridClock().RingColor, CircularLight = false }, reset);
    }

    [Fact]
    public void AnalogClockKeepsTheOptionsOfEachStyleAndUsesFixedLocalTransitions()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        var layouts = database.GridLayouts;
        var classic = GridAnalogClock.Read("""{"ShowSecondHand":false,"Sweep":true,"TickSound":true}""");
        classic = classic.With("face", "bca807").With("rim", "false");
        long widget = layouts.CreateWidget(profile, GridWidgetKind.AnalogClock, analog: classic);
        var dayNight = (classic with { Style = GridAnalogStyle.DayNight }).With("night", "1380").With("dawn", "421");
        layouts.UpdateWidget(profile, widget, null, null, analog: dayNight);

        var saved = new LauncherDatabase(DatabasePath).GridLayouts.Widgets(profile).Single().AnalogClock!;
        Assert.Equal(GridAnalogStyle.DayNight, saved.Style);
        Assert.False(saved.ShowSecondHand);
        Assert.True(saved.Sweep);
        Assert.DoesNotContain("TickSound", System.Text.Json.JsonSerializer.Serialize(saved), StringComparison.Ordinal);
        Assert.False(saved.SupportsDate);
        Assert.True((saved with { Style = GridAnalogStyle.Elegant }).SupportsDate);
        Assert.Equal("bca807", (saved with { Style = GridAnalogStyle.Classic }).Colour("face", "ffffff"));
        Assert.False((saved with { Style = GridAnalogStyle.Classic }).Toggle("rim"));
        Assert.Equal((3, 2, 1f), saved.Sky(new DateTime(2026, 12, 16, 0, 20, 0), true));
        Assert.Equal((0, 3, 0.5f), saved.Sky(new DateTime(2026, 12, 16, 6, 15, 0), true));
        Assert.Equal((0, 3, 1f), saved.Sky(new DateTime(2026, 12, 16, 6, 15, 0), false));
        Assert.Equal((2, 1, 1f), saved.Sky(new DateTime(2026, 12, 16, 20, 59, 0), true));
        var reset = saved.ResetStyle();
        Assert.Equal(1260, reset.Choice("night", 1260, 1439));
        Assert.Equal(360, reset.Choice("dawn", 360, 1439));
        Assert.Equal("bca807", (reset with { Style = GridAnalogStyle.Classic }).Colour("face", "ffffff"));
        Assert.Throws<ArgumentException>(() => layouts.CreateWidget(profile, GridWidgetKind.Clock, analog: saved));
    }

    [Fact]
    public void OnlyImageWidgetsKeepLargeSizes()
    {
        foreach (var kind in Enum.GetValues<GridWidgetKind>().Where(kind => kind != GridWidgetKind.Image))
            Assert.Equal([(1, 1), (2, 1)], GridWidget.Sizes(kind));
        Assert.Equal([(1, 1), (2, 1), (2, 2), (3, 2)], GridWidget.Sizes(GridWidgetKind.Image));
        Assert.Equal((2, 1), GridWidget.Fit(GridWidgetKind.Clock, 2, 2));
        Assert.Equal((1, 1), GridWidget.Fit(GridWidgetKind.App, 1, 1));
        Assert.Equal((3, 2), GridWidget.Fit(GridWidgetKind.Image, 3, 2));
    }

    [Fact]
    public void RandomGameWidgetIsStoredWithTheSizesOfTheLastGame()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        var layouts = database.GridLayouts;
        long widget = layouts.CreateWidget(profile, GridWidgetKind.RandomGame);
        layouts.ResizeWidget(profile, widget, 2, 1);

        var saved = new LauncherDatabase(DatabasePath).GridLayouts.Widgets(profile).Single();
        Assert.Equal((GridWidgetKind.RandomGame, 2, 1, (string?)null), (saved.Kind, saved.Width, saved.Height, saved.Target));
        Assert.Equal(GridWidget.Sizes(GridWidgetKind.LastGame), GridWidget.Sizes(GridWidgetKind.RandomGame));
        Assert.Throws<ArgumentException>(() => layouts.CreateWidget(profile, GridWidgetKind.RandomGame, target: "game:1"));
    }

    [Fact]
    public void ClockVariantsRemainIndependentAndRetiredOptionsAreDropped()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        var themes = new GridClockThemes
        {
            Values = new()
            {
                ["DarkHour.variant"] = "3", ["DarkHour.auto"] = "true", ["DarkHour.start"] = "0", ["DarkHour.end"] = "60",
                ["Fog.variant"] = "2", ["Fog.auto"] = "true", ["Fog.start"] = "1320", ["Fog.end"] = "360", ["Fog.radio"] = "true",
                ["Jewel.dayCharacters"] = "true", ["Jewel.outfit"] = "1", ["Jewel.expression"] = "3", ["Jewel.characters"] = "false"
            }
        };
        var legacy = GridClock.Read(System.Text.Json.JsonSerializer.Serialize(new GridClock { Themes = themes }));
        Assert.Equal(new[] { "DarkHour.variant", "Fog.variant", "Jewel.characters" }, legacy.Themes.Values.Keys.Order());
        long digitalId = database.GridLayouts.CreateWidget(profile, GridWidgetKind.Clock,
            clock: new GridClock { Style = GridClockStyle.DarkHour, Themes = themes, Use24Hour = false, ShowSeconds = true });
        long analogId = database.GridLayouts.CreateWidget(profile, GridWidgetKind.AnalogClock,
            analog: new GridAnalogClock { Style = GridAnalogStyle.Fog, Themes = themes.For(GridClockTheme.Fog).Set("variant", "3"), ShowSecondHand = false });
        var widgets = new LauncherDatabase(DatabasePath).GridLayouts.Widgets(profile).ToDictionary(widget => widget.Id);
        var digital = widgets[digitalId].Clock!;
        var dark = digital.Themes.For(GridClockTheme.DarkHour);
        var fog = widgets[analogId].AnalogClock!.Themes.For(GridClockTheme.Fog);
        Assert.Equal(3, fog.Selected);
        Assert.Equal(2, digital.Themes.For(GridClockTheme.Fog).Selected);
        Assert.Equal(0, digital.Themes.For(GridClockTheme.Jewel).Selected);
        Assert.DoesNotContain("Fog.radio", digital.Themes.Values.Keys);
        Assert.DoesNotContain("Fog.radio", widgets[analogId].AnalogClock!.Themes.Values.Keys);
        Assert.True(digital.HasSeconds);
        Assert.False(widgets[analogId].AnalogClock!.ShowSecondHand);
        Assert.Equal(3, dark.Selected);
        Assert.False(digital.Themes.For(GridClockTheme.Jewel).Enabled("characters"));
        Assert.Equal(legacy.Themes.Values.Keys.Order(), widgets[analogId].AnalogClock!.Themes.Values.Keys.Order());
        var resetDigital = digital.ResetStyle();
        Assert.Equal(GridClockStyle.DarkHour, resetDigital.Style);
        Assert.True(resetDigital.HasSeconds);
        Assert.False(resetDigital.Use24Hour);
        Assert.Equal(0, resetDigital.Themes.For(GridClockTheme.DarkHour).Selected);
        Assert.Equal(2, resetDigital.Themes.For(GridClockTheme.Fog).Selected);
    }

    [Fact]
    public void PlacedLayoutAndIconsArePersisted()
    {
        var database = new LauncherDatabase(DatabasePath);
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        string folder = Directory.CreateDirectory(Path.Combine(_temp.FullName, "Games")).FullName;
        foreach (string name in new[] { "a", "b", "c" })
        {
            File.WriteAllText(Path.Combine(folder, name + ".exe"), "game");
            database.Library.Import(new GameImport(GameSource.Windows, Path.Combine(folder, name + ".exe"), "Windows", Title: name.ToUpperInvariant()));
        }
        var layouts = database.GridLayouts;
        var games = database.Library.ListAll(profile);
        var arrangement = layouts.Arrange(profile, games);
        layouts.SavePlaced(profile, arrangement, [(0, 5), (1, 0), (2, 2)]);
        var placed = layouts.Arrange(profile, games);
        Assert.Equal(6, placed.Count);
        Assert.Equal(arrangement[0]!.Game!.Id, placed[5]!.Game!.Id);
        Assert.Null(placed[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => layouts.SavePlaced(profile, arrangement, [(0, 1), (1, 1)]));

        string image = Path.Combine(_temp.FullName, "back.png");
        File.WriteAllBytes(image, [137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3]);
        long first = games[0].Id;
        layouts.SetGameIcon(profile, first, GridIconStyle.Logo, new GridIconBackground(GridIconBackgroundKind.Image, Image: image));
        var icon = layouts.GameIcons(profile)[first];
        Assert.Equal(GridIconStyle.Logo, icon.Style);
        Assert.NotNull(database.GridMedia.PathOf(icon.Background!.Image!));
        layouts.SetGameIcon(profile, first, GridIconStyle.Auto, null);
        Assert.Empty(layouts.GameIcons(profile));
        Assert.Null(database.GridMedia.PathOf(icon.Background.Image!));

        long box = layouts.CreateFolder(profile, "Box", null, GridFolderOpen.Inline);
        layouts.SetFolderLook(profile, box, GridFolderLook.Image, image);
        var withImage = layouts.Folders(profile).Single();
        Assert.Equal((GridFolderOpen.Inline, GridFolderLook.Image), (withImage.Open, withImage.Look));
        Assert.NotNull(database.GridMedia.PathOf(withImage.Image!));
        layouts.SetFolderLook(profile, box, GridFolderLook.Platform, platform: "Nintendo 64");
        var console = layouts.Folders(profile).Single();
        Assert.Equal(("Nintendo 64", null), (console.Platform, console.Image));
        Assert.Null(database.GridMedia.PathOf(withImage.Image!));
    }

    [Fact]
    public void CustomisationOptionsRoundTripAndAreClamped()
    {
        var look = GridAppearance.Default with
        {
            BackgroundBlur = 140, BackgroundShade = -80, IconCorners = 9, Spacing = 10, SelectionScale = 130, SoundVolume = -5,
            Selection = GridSelectionStyle.Pulse, SelectionColor = "#FF4FD8", Hidden = GridChrome.Music | GridChrome.Hints,
            Details = GridDetails.Platform | GridDetails.Rating, Typography = GridTypography.Classic, Jump = GridJumpButton.R3
        };
        var read = GridAppearance.FromJson(look.ToJson());
        Assert.Equal(100, read.BackgroundBlur);
        Assert.Equal(-50, read.BackgroundShade);
        Assert.Equal(4, read.IconCorners);
        Assert.Equal(50, read.Spacing);
        Assert.Equal(115, read.SelectionScale);
        Assert.Equal(0, read.SoundVolume);
        Assert.Equal("ff4fd8", read.SelectionColor);
        Assert.False(read.Shows(GridChrome.Music));
        Assert.True(read.Shows(GridChrome.Search));
        Assert.Equal(GridDetails.Platform | GridDetails.Rating, read.Details);
        Assert.Equal(GridJumpButton.R3, read.Jump);
        // Older saves without the new options keep the Grid as it looked.
        var old = GridAppearance.FromJson("{\"Distribution\":\"Full\"}");
        Assert.Equal(GridAppearance.Default with { Distribution = GridDistribution.Full }, old);
    }

    [Fact]
    public void SavedThemesSwitchByHourAndByCollection()
    {
        var night = GridAppearance.Default with { Color = "1e2a45", Color2 = "0c111f", Particles = true };
        var look = night.SaveTheme("Noche");
        look = (look with { Color = "f3f5fa", Color2 = "dfe6f1", Particles = false }).SaveTheme("Día");
        Assert.Equal(["Noche", "Día"], look.Themes.Select(theme => theme.Name));
        Assert.Equal(look, GridAppearance.FromJson(look.ToJson()));

        var used = look.UseTheme("Noche");
        Assert.True(used.Particles);
        Assert.Equal(2, used.Themes.Count);

        var ruled = look with { DayTheme = "Día", NightTheme = "Noche" };
        Assert.False(ruled.Effective(null, new DateTime(2026, 12, 20, 12, 0, 0)).Particles);
        Assert.True(ruled.Effective(null, new DateTime(2026, 12, 20, 23, 0, 0)).Particles);

        var collection = ruled with { CollectionThemes = new Dictionary<string, string> { ["7"] = "Noche" } };
        Assert.True(collection.Effective(7, new DateTime(2026, 12, 20, 12, 0, 0)).Particles);
        Assert.False(collection.Effective(8, new DateTime(2026, 12, 20, 12, 0, 0)).Particles);

        var removed = collection.DeleteTheme("Noche");
        Assert.Single(removed.Themes);
        Assert.Equal("", removed.NightTheme);
        Assert.Empty(removed.CollectionThemes);
    }

    private long Version()
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version;";
        return (long)command.ExecuteScalar()!;
    }

    private static long Insert(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        return (long)command.ExecuteScalar()!;
    }

    private static void Execute(SqliteConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
    }
}
