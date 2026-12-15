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
        database.Profiles.CreateAndActivate("Current profile", DefaultProfile);
        string backup = Local("previous.plbackup");
        using (var old = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup, Pooling = false }.ToString()))
        {
            old.Open();
            using var transaction = old.BeginTransaction();
            LauncherDatabase.Migrate(old, transaction, targetVersion: 3);
            using var command = new SqliteCommand("""
                INSERT INTO profiles(id, name, language, interfaces, startup) VALUES(1, 'Older export', 2, 1, 1);
                INSERT INTO app_state(id, active_profile) VALUES(1, 1);
                """, old, transaction);
            command.ExecuteNonQuery();
            transaction.Commit();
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
