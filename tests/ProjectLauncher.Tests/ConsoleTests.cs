using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class ConsoleTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("project-launcher-console-");
    private string Database => Path.Combine(_directory.FullName, "data.sqlite");

    [Fact]
    public void EachInterfaceAfterAConsoleKeepsItsOwnTutorialAndLook()
    {
        var database = new LauncherDatabase(Database);
        Assert.Equal(6, LauncherInterfaces.Consoles.Count());
        foreach (var type in LauncherInterfaces.Consoles)
        {
            Assert.True(type.IsConsole());
            long profile = database.Profiles.CreateAndActivate(type.ToString(), new(LauncherLanguage.Spanish, type, type));
            var saved = database.Profiles.GetActiveProfile()!.Settings;
            Assert.Equal((type, type), (saved.Interfaces, saved.StartupInterface));

            database.Profiles.CompleteTutorial(profile, type);
            foreach (var other in LauncherInterfaces.Consoles)
                Assert.Equal(other == type, database.Profiles.HasCompletedTutorial(profile, other));

            Assert.Equal(ConsolePreferences.Default, database.Consoles.GetPreferences(profile, type));
            var look = new ConsolePreferences { Tone = 3, Scene = 2, Detail = 1, Motion = false, Clock24 = false, Ambient = false, Sounds = false };
            database.Consoles.SavePreferences(profile, type, look);
            foreach (var other in LauncherInterfaces.Consoles)
                Assert.Equal(other == type ? look : ConsolePreferences.Default, database.Consoles.GetPreferences(profile, other));
            Assert.Throws<ArgumentException>(() => database.Consoles.SavePreferences(profile, type, look with { Tone = ConsolePreferences.Most + 1 }));
            Assert.Throws<ArgumentException>(() => database.Consoles.SavePreferences(profile, type, look with { Scene = -1 }));
        }
        Assert.False(LauncherInterface.Spiral.IsConsole());
        Assert.Throws<ArgumentOutOfRangeException>(() => database.Consoles.GetPreferences(1, LauncherInterface.Grid));
    }

    [Fact]
    public void AProfileThatHadEveryInterfaceGetsTheSixAndTheOthersDoNot()
    {
        var database = new LauncherDatabase(Database);
        long all = database.Profiles.CreateAndActivate("Todas", new(LauncherLanguage.Spanish, LauncherInterface.All, LauncherInterface.Spiral));
        var few = LauncherInterface.Grid | LauncherInterface.Spiral;
        long some = database.Profiles.CreateAndActivate("Algunas", new(LauncherLanguage.Spanish, few, LauncherInterface.Spiral));
        using (var connection = database.Open())
        using (var older = connection.CreateCommand())
        {
            older.CommandText = "UPDATE profiles SET interface_all=63 WHERE name='Todas';ALTER TABLE profiles DROP COLUMN interface_every;ALTER TABLE profiles DROP COLUMN interface_lead;DROP TABLE console_preferences;DROP TABLE console_tutorials;ALTER TABLE profiles DROP COLUMN intros;"
                + $"PRAGMA user_version={LauncherDatabase.SchemaVersion - 2};";
            older.ExecuteNonQuery();
        }
        var profiles = new LauncherDatabase(Database).Profiles.ListProfiles();
        Assert.Equal((LauncherInterface.All, LauncherInterface.Spiral), (profiles.Single(item => item.Id == all).Settings.Interfaces, profiles.Single(item => item.Id == all).Settings.StartupInterface));
        Assert.Equal((few, LauncherInterface.Spiral), (profiles.Single(item => item.Id == some).Settings.Interfaces, profiles.Single(item => item.Id == some).Settings.StartupInterface));
    }

    public void Dispose() => _directory.Delete(true);
}
