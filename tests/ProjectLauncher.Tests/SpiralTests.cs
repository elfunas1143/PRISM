using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class SpiralTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("project-launcher-spiral-");
    private string Database => Path.Combine(_directory.FullName, "data.sqlite");
    private static readonly ProfileSettings Alone = new(LauncherLanguage.Spanish, LauncherInterface.Spiral, LauncherInterface.Spiral);

    [Fact]
    public void SpiralIsASixthInterfaceWithItsOwnTutorialLookAndCard()
    {
        var database = new LauncherDatabase(Database);
        long profile = database.Profiles.CreateAndActivate("Ana", Alone);
        var saved = database.Profiles.GetActiveProfile()!.Settings;
        Assert.Equal((LauncherInterface.Spiral, LauncherInterface.Spiral), (saved.Interfaces, saved.StartupInterface));
        database.Profiles.UpdateSettings(profile, Alone with { Interfaces = LauncherInterface.All, StartupInterface = LauncherInterface.Wii });
        saved = Assert.Single(database.Profiles.ListProfiles()).Settings;
        Assert.Equal((LauncherInterface.All, LauncherInterface.Wii), (saved.Interfaces, saved.StartupInterface));

        database.Profiles.CompleteTutorial(profile, LauncherInterface.Spiral);
        Assert.True(database.Profiles.HasCompletedTutorial(profile, LauncherInterface.Spiral));
        Assert.False(database.Profiles.HasCompletedTutorial(profile, LauncherInterface.Wii));

        Assert.Equal(SpiralPreferences.Default, database.Spiral.GetPreferences(profile));
        var look = new SpiralPreferences
        {
            Colour = SpiralColour.Night, Backdrop = SpiralBackdrop.Spiral, Motion = false, Swing = false, Corner = SpiralCorner.Left, Card = SpiralCardColour.Red,
            Clock24 = false, Sounds = false, Mode = SpiralCardMode.Minigame, Game = 7, Record = 31
        };
        database.Spiral.SavePreferences(profile, look);
        Assert.Equal(look, database.Spiral.GetPreferences(profile));
        // Going back to the usual look does not touch what is in the card.
        Assert.Equal(SpiralPreferences.Default with { Mode = SpiralCardMode.Minigame, Game = 7, Record = 31 }, look.Reset());
        Assert.Throws<ArgumentException>(() => database.Spiral.SavePreferences(profile, look with { Mode = (SpiralCardMode)9 }));
        Assert.Throws<ArgumentException>(() => database.Spiral.SavePreferences(profile, look with { Record = -1 }));
    }

    [Fact]
    public void AProfileThatHadEveryInterfaceGetsTheNewOneAndTheOthersDoNot()
    {
        var database = new LauncherDatabase(Database);
        long all = database.Profiles.CreateAndActivate("Todas", Alone with { Interfaces = LauncherInterface.All });
        long some = database.Profiles.CreateAndActivate("Algunas", new(LauncherLanguage.Spanish, LauncherInterface.Grid | LauncherInterface.Wii, LauncherInterface.Wii));
        using (var connection = database.Open())
        using (var older = connection.CreateCommand())
        {
            older.CommandText = """
                UPDATE profiles SET interface_all=31, interface_first=16 WHERE name='Todas';
                ALTER TABLE profiles DROP COLUMN spiral_tutorial;
                DROP TABLE spiral_preferences;
                ALTER TABLE profiles DROP COLUMN interface_every;
                ALTER TABLE profiles DROP COLUMN interface_lead;
                DROP TABLE console_preferences;
                DROP TABLE console_tutorials;
                ALTER TABLE profiles DROP COLUMN intros;
                """ + $"PRAGMA user_version={LauncherDatabase.SchemaVersion - 3};";
            older.ExecuteNonQuery();
        }
        var profiles = new LauncherDatabase(Database).Profiles.ListProfiles();
        Assert.Equal(LauncherInterface.All, profiles.Single(item => item.Id == all).Settings.Interfaces);
        Assert.Equal(LauncherInterface.Grid | LauncherInterface.Wii, profiles.Single(item => item.Id == some).Settings.Interfaces);
    }

    public void Dispose() => _directory.Delete(true);
}
