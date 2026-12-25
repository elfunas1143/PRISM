using Microsoft.Data.Sqlite;
using ProjectLauncher.Core;
using System.Globalization;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("launcher-profile-test-");
    private string Database => Path.Combine(_directory.FullName, "launcher.sqlite");

    [Fact]
    public void ProfilesKeepIndependentSettingsAfterRestart()
    {
        var spanish = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.All, LauncherInterface.Shelf);
        var english = new ProfileSettings(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid);
        var store = new ProfileStore(Database);
        Assert.Null(store.GetActiveProfile());

        long first = store.CreateAndActivate("Ana", spanish);
        long second = store.CreateAndActivate("Lee", english);
        store.CompleteTutorial(first, LauncherInterface.Grid);
        store.CompleteTutorial(first, LauncherInterface.Grid);
        var reopened = new ProfileStore(Database);
        Assert.Equal(second, reopened.GetActiveProfile()?.Id);
        Assert.Equal(2, reopened.ListProfiles().Count);
        Assert.True(reopened.HasCompletedTutorial(first, LauncherInterface.Grid));
        Assert.False(reopened.HasCompletedTutorial(first, LauncherInterface.Shelf));
        Assert.False(reopened.HasCompletedTutorial(second, LauncherInterface.Grid));
        reopened.Activate(first);
        Assert.Equal(new LauncherProfile(first, "Ana", spanish), reopened.GetActiveProfile());
        reopened.UpdateSettings(first, spanish with { StartupInterface = LauncherInterface.Xmb });
        Assert.Equal(LauncherInterface.Xmb, new ProfileStore(Database).GetActiveProfile()?.Settings.StartupInterface);
        Assert.Equal(english, reopened.ListProfiles().Single(profile => profile.Id == second).Settings);
        // The start of the consoles is on until it is switched off, for that profile only.
        Assert.True(reopened.GetActiveProfile()!.Settings.Intros);
        reopened.UpdateSettings(first, spanish with { Intros = false });
        Assert.False(new ProfileStore(Database).GetActiveProfile()!.Settings.Intros);
        Assert.True(reopened.ListProfiles().Single(profile => profile.Id == second).Settings.Intros);
        Assert.Throws<KeyNotFoundException>(() => reopened.Activate(0));
        Assert.Equal(first, reopened.GetActiveProfile()?.Id);
    }

    [Fact]
    public void InvalidSetupLeavesNoProfileAndCanRestart()
    {
        var store = new ProfileStore(Database);
        var invalid = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Shelf);
        Assert.Throws<ArgumentOutOfRangeException>(() => store.CreateAndActivate("Ana", invalid));
        Assert.Throws<ArgumentOutOfRangeException>(() => store.CreateAndActivate(" ", invalid with { StartupInterface = LauncherInterface.Grid }));
        Assert.Empty(new ProfileStore(Database).ListProfiles());
    }

    [Fact]
    public void FailedMigrationRollsBackSchemaChanges()
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE app_state (id INTEGER PRIMARY KEY);";
        command.ExecuteNonQuery();

        Assert.Throws<SqliteException>(() => new ProfileStore(Database));
        command.CommandText = "PRAGMA user_version;";
        Assert.Equal(0L, command.ExecuteScalar());
        command.CommandText = "SELECT COUNT(*) FROM sqlite_schema WHERE name='profiles';";
        Assert.Equal(0L, command.ExecuteScalar());
    }

    [Fact]
    public void RefusesNewerSchemaWithoutChangingVersion()
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version=999;";
        command.ExecuteNonQuery();

        Assert.Throws<UnsupportedSchemaException>(() => new ProfileStore(Database));
        command.CommandText = "PRAGMA user_version;";
        Assert.Equal(999L, command.ExecuteScalar());
    }

    [Theory]
    [InlineData("es-MX", LauncherLanguage.Spanish)]
    [InlineData("en-US", LauncherLanguage.English)]
    [InlineData("fr-CA", LauncherLanguage.English)]
    public void UsesSpanishForSpanishCulturesAndEnglishOtherwise(string name, LauncherLanguage expected) =>
        Assert.Equal(expected, ProfileSettings.DetectLanguage(CultureInfo.GetCultureInfo(name)));

    [Fact]
    public void AvatarsAreADefaultOrAPictureAndTravelWithBackups()
    {
        var database = new LauncherDatabase(Database);
        var settings = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.All, LauncherInterface.Grid);
        long ana = database.Profiles.CreateAndActivate("Ana", settings);
        long lee = database.Profiles.CreateAndActivate("Lee", settings);
        Assert.Equal(ProfileAvatar.Initial, database.Profiles.GetAvatar(ana));

        database.Profiles.SetAvatar(ana, new ProfileAvatar("planet", null));
        byte[] picture = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3];
        database.Profiles.SetAvatar(lee, new ProfileAvatar(null, picture));
        Assert.Equal("planet", database.Profiles.GetAvatar(ana).Preset);
        Assert.Equal(picture, database.Profiles.GetAvatar(lee).Image);

        Assert.Throws<ArgumentException>(() => database.Profiles.SetAvatar(ana, new ProfileAvatar("planet", picture)));
        Assert.Throws<ArgumentException>(() => database.Profiles.SetAvatar(ana, new ProfileAvatar("Bad Key", null)));
        Assert.Throws<ArgumentException>(() => database.Profiles.SetAvatar(ana, new ProfileAvatar(null, [1, 2, 3, 4, 5, 6, 7, 8, 9])));
        Assert.Throws<ArgumentException>(() => database.Profiles.SetAvatar(ana, new ProfileAvatar(null,
            [.. picture[..8], .. new byte[ProfileStore.MaxAvatarBytes]])));
        Assert.Throws<KeyNotFoundException>(() => database.Profiles.SetAvatar(999, ProfileAvatar.Initial));

        string backup = Path.Combine(_directory.FullName, "avatars.plbackup");
        database.Backups.Export(backup);
        database.Backups.Reset();
        database.Backups.Restore(backup);
        Assert.Equal("planet", database.Profiles.GetAvatar(ana).Preset);
        Assert.Equal(picture, database.Profiles.GetAvatar(lee).Image);
        database.Profiles.SetAvatar(lee, ProfileAvatar.Initial);
        Assert.Equal(ProfileAvatar.Initial with { }, database.Profiles.GetAvatar(lee) with { });
        SqliteConnection.ClearAllPools();
    }

    [Fact]
    public void ThePanelIsAFourthInterfaceWithItsOwnTutorialAndLook()
    {
        var database = new LauncherDatabase(Database);
        // On its own, although the first columns of the table never knew about it.
        var alone = new ProfileSettings(LauncherLanguage.Spanish, LauncherInterface.Panel, LauncherInterface.Panel);
        long profile = database.Profiles.CreateAndActivate("Ana", alone);
        Assert.Equal((LauncherInterface.Panel, LauncherInterface.Panel),
            (database.Profiles.GetActiveProfile()!.Settings.Interfaces, database.Profiles.GetActiveProfile()!.Settings.StartupInterface));
        database.Profiles.UpdateSettings(profile, alone with { Interfaces = LauncherInterface.Shelf | LauncherInterface.Panel });
        var saved = Assert.Single(database.Profiles.ListProfiles()).Settings;
        Assert.Equal((LauncherInterface.Shelf | LauncherInterface.Panel, LauncherInterface.Panel), (saved.Interfaces, saved.StartupInterface));

        Assert.False(database.Profiles.HasCompletedTutorial(profile, LauncherInterface.Panel));
        database.Profiles.CompleteTutorial(profile, LauncherInterface.Panel);
        Assert.True(database.Profiles.HasCompletedTutorial(profile, LauncherInterface.Panel));
        Assert.False(database.Profiles.HasCompletedTutorial(profile, LauncherInterface.Shelf));

        Assert.Equal(PanelPreferences.Default, database.Panel.GetPreferences(profile));
        var look = new PanelPreferences { Tone = PanelTone.Blue, Emblem = PanelEmblem.Prism, MovingMesh = false, Sounds = false, Ambience = false };
        database.Panel.SavePreferences(profile, look);
        Assert.Equal(look, database.Panel.GetPreferences(profile));
        Assert.Throws<ArgumentException>(() => database.Panel.SavePreferences(profile, look with { Tone = (PanelTone)9 }));
    }

    [Theory]
    [InlineData(7, 2, 4095)]
    [InlineData(5, 4, 5)]
    public void ProfilesWithEveryInterfaceReceiveTheNewOnes(int before, int startup, int after)
    {
        {
            using var connection = new SqliteConnection($"Data Source={Database};Pooling=False;Foreign Keys=True");
            connection.Open();
            using (var transaction = connection.BeginTransaction(deferred: false))
            {
                LauncherDatabase.Migrate(connection, transaction, LauncherDatabase.SchemaVersion - 5);
                transaction.Commit();
            }
            using var insert = connection.CreateCommand();
            insert.CommandText = $"INSERT INTO profiles(name, language, interfaces, startup) VALUES('Ana', 1, {before}, {startup});";
            insert.ExecuteNonQuery();
        }
        var settings = Assert.Single(new LauncherDatabase(Database).Profiles.ListProfiles()).Settings;
        Assert.Equal(((LauncherInterface)after, (LauncherInterface)startup), (settings.Interfaces, settings.StartupInterface));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
