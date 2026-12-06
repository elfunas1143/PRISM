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

    public void Dispose() => _directory.Delete(recursive: true);
}
