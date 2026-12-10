using Microsoft.Data.Sqlite;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class SettingsAndBackupTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-settings-test-");
    private string Local(string file) => Path.Combine(_temp.FullName, file);

    [Fact]
    public void GlobalControlsAndProfileAppearancesSurviveReopenIndependently()
    {
        string path = Local("data.sqlite");
        var database = new LauncherDatabase(path);
        long standard = database.Profiles.CreateAndActivate("Standard", DefaultProfile);
        var reading = new DisplayPreferences(130, true, true, 30);
        long accessible = database.Profiles.CreateAndActivate("Reading", DefaultProfile with { Display = reading });
        var controls = new ControlPreferences(ControllerSymbols.PlayStation, FaceButton.Right, FaceButton.Bottom, NavigationInput.Dpad, true);
        database.Preferences.SaveControls(controls);
        Assert.Throws<ArgumentException>(() => database.Preferences.SaveControls(controls with { Back = controls.Confirm }));
        Assert.Throws<ArgumentException>(() => database.Profiles.UpdateSettings(accessible,
            DefaultProfile with { Display = reading with { TextPercent = 999 } }));

        var reopened = new LauncherDatabase(path);
        Assert.Equal(controls, reopened.Preferences.GetControls());
        Assert.Equal(reading, reopened.Profiles.GetActiveProfile()?.Settings.Display);
        reopened.Profiles.Activate(standard);
        Assert.Equal(DisplayPreferences.Default, reopened.Profiles.GetActiveProfile()?.Settings.Display);
        Assert.Equal(controls, reopened.Preferences.GetControls());
    }

    [Fact]
    public void ArtworkRegionDefaultsOverridesAndInheritsAfterBackup()
    {
        var source = new LauncherDatabase(Local("artwork.sqlite"));
        source.Library.Import(new GameImport(GameSource.Cloud, "https://example.test/art", "PC", Title: "Artwork"));
        long game = Assert.Single(source.Library.ListPage().Entries).Id;
        Assert.Equal(new ArtworkRegionPreference(ArtworkRegion.Any, null), source.Preferences.GetArtworkRegion(game));
        source.Preferences.SetArtworkRegion(ArtworkRegion.LatinAmerica);
        source.Preferences.SetGameArtworkRegion(game, ArtworkRegion.Spain);
        Assert.Equal(ArtworkRegion.LatinAmerica, source.Preferences.GetArtworkRegion().Effective);
        Assert.Equal(ArtworkRegion.Spain, source.Preferences.GetArtworkRegion(game).Effective);
        Assert.Throws<ArgumentOutOfRangeException>(() => source.Preferences.SetArtworkRegion((ArtworkRegion)99));
        string backup = Local("artwork.plbackup");
        source.Backups.Export(backup);

        var destination = new LauncherDatabase(Local("restored-artwork.sqlite"));
        destination.Backups.Restore(backup);
        Assert.Equal(new ArtworkRegionPreference(ArtworkRegion.LatinAmerica, ArtworkRegion.Spain), destination.Preferences.GetArtworkRegion(game));
        destination.Preferences.SetGameArtworkRegion(game, ArtworkRegion.Any);
        Assert.Equal(ArtworkRegion.Any, destination.Preferences.GetArtworkRegion(game).Effective);
        destination.Preferences.SetGameArtworkRegion(game, null);
        Assert.Equal(ArtworkRegion.LatinAmerica, destination.Preferences.GetArtworkRegion(game).Effective);
        destination.Backups.Reset();
        Assert.Equal(new ArtworkRegionPreference(ArtworkRegion.Any, null), destination.Preferences.GetArtworkRegion(game));
    }

    [Fact]
    public void BackupRestoresDatabaseAndResetLeavesOriginalGameAndBackupFiles()
    {
        var source = new LauncherDatabase(Local("source.sqlite"));
        long active = source.Profiles.CreateAndActivate("Saved", DefaultProfile);
        source.Profiles.CompleteTutorial(active, LauncherInterface.Grid);
        source.Preferences.SaveControls(new ControlPreferences(Symbols: ControllerSymbols.Nintendo));
        string game = Local("synthetic.exe");
        File.WriteAllText(game, "synthetic fixture");
        source.Library.Import(new GameImport(GameSource.Windows, game, ""));
        string backup = Local("saved.plbackup");

        source.Backups.Export(backup);
        Assert.Throws<IOException>(() => source.Backups.Export(backup));
        source.Profiles.CreateAndActivate("Added after export", DefaultProfile);

        var destination = new LauncherDatabase(Local("destination.sqlite"));
        destination.Profiles.CreateAndActivate("To be replaced", DefaultProfile);
        destination.Backups.Restore(backup);
        Assert.Equal(active, destination.Profiles.GetActiveProfile()?.Id);
        Assert.Equal("Saved", Assert.Single(destination.Profiles.ListProfiles()).Name);
        Assert.True(destination.Profiles.HasCompletedTutorial(active, LauncherInterface.Grid));
        Assert.Equal(ControllerSymbols.Nintendo, destination.Preferences.GetControls().Symbols);
        Assert.Equal(game, Assert.Single(destination.Library.ListPage().Entries).Location);

        destination.Backups.Reset();
        Assert.Null(destination.Profiles.GetActiveProfile());
        Assert.Empty(destination.Profiles.ListProfiles());
        Assert.False(destination.Profiles.HasCompletedTutorial(active, LauncherInterface.Grid));
        Assert.Empty(destination.Library.ListPage().Entries);
        Assert.Equal(new ControlPreferences(), destination.Preferences.GetControls());
        Assert.True(File.Exists(game));
        Assert.True(File.Exists(backup));
        Assert.Equal(2, source.Profiles.ListProfiles().Count);
    }

    [Fact]
    public void RestoreWaitsForAReadInProgressInsteadOfFailing()
    {
        // R2: the interface may be reading the live database at the instant of the restore (P-R0-06).
        var source = new LauncherDatabase(Local("busy-source.sqlite"));
        long saved = source.Profiles.CreateAndActivate("Saved", DefaultProfile);
        string backup = Local("busy.plbackup");
        source.Backups.Export(backup);
        string livePath = Local("busy-live.sqlite");
        var live = new LauncherDatabase(livePath);
        live.Profiles.CreateAndActivate("Current", DefaultProfile);

        using var reader = new SqliteConnection($"Data Source={livePath};Pooling=False");
        reader.Open();
        var read = reader.BeginTransaction(deferred: true);
        using (var command = new SqliteCommand("SELECT COUNT(*) FROM profiles;", reader, read))
            command.ExecuteScalar();
        var release = Task.Run(async () =>
        {
            await Task.Delay(400);
            read.Dispose();
        });

        live.Backups.Restore(backup);
        release.Wait();

        Assert.Equal(saved, live.Profiles.GetActiveProfile()?.Id);
        Assert.Equal("Saved", live.Profiles.GetActiveProfile()?.Name);
    }

    [Fact]
    public void RestoreRejectsUnexpectedSchemaAndKeepsLiveData()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        database.Profiles.CreateAndActivate("Keep", DefaultProfile);
        string backup = Local("changed.plbackup");
        database.Backups.Export(backup);
        using (var changed = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Pooling = false }.ToString()))
        {
            changed.Open();
            using var command = new SqliteCommand("CREATE VIEW unexpected AS SELECT name FROM profiles;", changed);
            command.ExecuteNonQuery();
        }

        Assert.Throws<InvalidDataException>(() => database.Backups.Restore(backup));
        Assert.Equal("Keep", database.Profiles.GetActiveProfile()?.Name);
        Assert.Empty(Directory.GetFiles(_temp.FullName, "*.restore-*"));
    }

    [Fact]
    public void BackupVersionThreeIsValidatedAndMigratedBeforeRestore()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        database.Profiles.CreateAndActivate("Older export", DefaultProfile);
        string backup = Local("previous.plbackup");
        database.Backups.Export(backup);
        using (var old = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Pooling = false }.ToString()))
        {
            old.Open();
            using var command = new SqliteCommand("""
                DROP TABLE graphics_preferences; DROP TABLE sound_preferences;
                ALTER TABLE profiles DROP COLUMN avatar_image;
                ALTER TABLE profiles DROP COLUMN avatar_preset;
                DROP TABLE interface_tutorials;
                DROP TABLE game_display_platforms;
                DROP TABLE game_artwork_locks;
                ALTER TABLE game_media DROP COLUMN source_provider;
                ALTER TABLE game_media DROP COLUMN source_image;
                ALTER TABLE game_media DROP COLUMN source_label;
                DROP TABLE artwork_providers;
                DROP TABLE control_shortcuts;
                DROP TABLE package_choices;
                DROP TABLE community_packages;
                DROP TABLE external_apps;
                DROP TABLE windows_preferences;
                DROP TABLE video_preferences;
                    DROP TABLE game_videos;
                    DROP TABLE game_soundtracks;
                DROP TABLE music_plays;
                DROP TABLE music_playlist_tracks;
                DROP TABLE music_playlists;
                DROP TABLE music_favorite_tracks;
                DROP TABLE music_favorite_albums;
                DROP TABLE music_tracks;
                DROP TABLE music_albums;
                DROP TABLE music_preferences;
                DROP TABLE xmb_game_representations;
                DROP TABLE xmb_preferences;
                DROP TABLE shelf_logos;
                DROP TABLE shelf_decorations;
                    DROP TABLE shelf_game_positions;
                    DROP TABLE shelf_rows;
                    DROP TABLE user_collection_games;
                    DROP TABLE user_collections;
                    DROP TABLE shelf_preferences;
                    DROP TABLE manual_positions;
                DROP TABLE game_physical_dimensions;
                DROP TABLE game_physical_formats;
                DROP TABLE grid_game_icons;
                DROP TABLE grid_folder_games;
                DROP TABLE grid_cells;
                DROP TABLE grid_folders;
                DROP TABLE grid_widgets;
                DROP TABLE grid_preferences;
                DROP TABLE game_emulator_arguments;
                DROP TABLE game_emulator_choice;
                DROP TABLE emulator_platforms;
                DROP TABLE emulators;
                DROP TABLE game_sessions;
                DROP TABLE resource_storage_settings;
                DROP TABLE artwork_region_overrides;
                DROP TABLE artwork_preferences;
                DROP TABLE profile_game_preferences;
                DROP TABLE steam_installations;
                DROP TABLE steam_scan_settings;
                DROP TABLE epic_installations;
                DROP TABLE epic_scan_settings;
                DROP TRIGGER forget_replaced_media_edit;
                DROP TABLE game_media_edits;
                DROP TABLE metadata_requests;
                DROP TABLE game_metadata;
                DROP TABLE metadata_preferences;
                DROP TABLE resource_downloads;
                ALTER TABLE profiles DROP COLUMN resource_download_mode;
                ALTER TABLE profiles DROP COLUMN resource_kinds;
                DROP TABLE game_media;
                DROP TABLE media_objects;
                PRAGMA user_version=3;
                """, old);
            command.ExecuteNonQuery();
        }

        database.Backups.Reset();
        database.Backups.Restore(backup);
        Assert.Equal("Older export", database.Profiles.GetActiveProfile()?.Name);
        Assert.Empty(database.Resources.List(1));
    }

    [Fact]
    public void RestoreRejectsNonDatabaseAndDoesNotTouchCurrentProfiles()
    {
        var database = new LauncherDatabase(Local("data.sqlite"));
        database.Profiles.CreateAndActivate("Keep", DefaultProfile);
        string invalid = Local("invalid.plbackup");
        File.WriteAllText(invalid, "not a SQLite file");
        Assert.Throws<SqliteException>(() => database.Backups.Restore(invalid));
        Assert.Equal("Keep", database.Profiles.GetActiveProfile()?.Name);
    }

    private static ProfileSettings DefaultProfile => new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
    public void Dispose() => _temp.Delete(recursive: true);
}
