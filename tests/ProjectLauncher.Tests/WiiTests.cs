using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class WiiTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("project-launcher-wii-");
    private string Database => Path.Combine(_directory.FullName, "data.sqlite");
    private static readonly ProfileSettings Alone = new(LauncherLanguage.Spanish, LauncherInterface.Wii, LauncherInterface.Wii);

    private static long Game(LauncherDatabase database, string title)
    {
        using var connection = database.Open();
        using var insert = connection.CreateCommand();
        insert.CommandText = $"INSERT INTO games(source, location, location_key, title, title_key, platform, platform_key, edition, edition_key) VALUES(2, 'C:/{title}.exe', 'c:/{title}.exe', '{title}', '{title}', 'PC', 'pc', '', '') RETURNING id;";
        return (long)insert.ExecuteScalar()!;
    }

    [Fact]
    public void TheWiiMenuIsAFifthInterfaceWithItsOwnTutorialLookOrderAndNotes()
    {
        var database = new LauncherDatabase(Database);
        long profile = database.Profiles.CreateAndActivate("Ana", Alone);
        var saved = database.Profiles.GetActiveProfile()!.Settings;
        Assert.Equal((LauncherInterface.Wii, LauncherInterface.Wii), (saved.Interfaces, saved.StartupInterface));
        database.Profiles.UpdateSettings(profile, Alone with { Interfaces = LauncherInterface.Panel | LauncherInterface.Wii, StartupInterface = LauncherInterface.Panel });
        saved = Assert.Single(database.Profiles.ListProfiles()).Settings;
        Assert.Equal((LauncherInterface.Panel | LauncherInterface.Wii, LauncherInterface.Panel), (saved.Interfaces, saved.StartupInterface));

        database.Profiles.CompleteTutorial(profile, LauncherInterface.Wii);
        Assert.True(database.Profiles.HasCompletedTutorial(profile, LauncherInterface.Wii));
        Assert.False(database.Profiles.HasCompletedTutorial(profile, LauncherInterface.Panel));

        Assert.Equal(WiiPreferences.Default, database.Wii.GetPreferences(profile));
        var look = new WiiPreferences { Colour = WiiColour.Pink, Dark = true, Clock24 = true, Names = false, Motion = WiiMotion.Selected, Music = false, Sounds = false, Hand = WiiHand.Green, IconShows = WiiShow.Cover, BannerShows = WiiShow.Logo };
        database.Wii.SaveOrder(profile, ["disc", "g4", "music", "g4"]);
        database.Wii.SavePreferences(profile, look);
        Assert.Equal(look, database.Wii.GetPreferences(profile));
        Assert.Equal(["disc", "g4", "music"], database.Wii.GetOrder(profile));
        Assert.Throws<ArgumentException>(() => database.Wii.SavePreferences(profile, look with { Hand = (WiiHand)7 }));
        Assert.Throws<ArgumentException>(() => database.Wii.SavePreferences(profile, look with { IconShows = (WiiShow)7 }));

        var day = new DateOnly(2026, 12, 24);
        long note = database.Wii.AddNote(profile, day, "  Seguir con Celeste ");
        Assert.Equal("Seguir con Celeste", Assert.Single(database.Wii.Notes(profile, day.AddDays(-3), day)).Text);
        Assert.Empty(database.Wii.Notes(profile, day.AddDays(1), day.AddDays(9)));
        Assert.Throws<ArgumentException>(() => database.Wii.AddNote(profile, day, " "));
        database.Wii.RemoveNote(profile, note);
        Assert.Empty(database.Wii.Notes(profile, day, day));
    }

    [Fact]
    public void AChannelKeepsWhatItShowsItsCropAndItsLogoAndTheOldAnimationsDoNotCount()
    {
        var database = new LauncherDatabase(Database);
        database.Profiles.CreateAndActivate("Ana", Alone);
        long game = Game(database, "Celeste"), other = Game(database, "Hades");
        var look = new WiiLook { Show = WiiShow.LogoOver, X = 0.7f, Zoom = 1.8f, LogoSize = 1.2f, LogoDelay = 2, Entrance = WiiEntrance.Drop, Rest = WiiRest.Shine };
        database.Wii.SaveChannel(game, WiiPart.Icon, WiiLook.Default with { Show = WiiShow.Cover });
        database.Wii.SaveChannel(game, WiiPart.Banner, look);
        Assert.Equal(look, database.Wii.Channels()[(game, WiiPart.Banner)]);
        Assert.Equal(WiiShow.Cover, database.Wii.Channels()[(game, WiiPart.Icon)].Show);
        Assert.Throws<ArgumentException>(() => database.Wii.SaveChannel(game, WiiPart.Icon, WiiLook.Default with { Zoom = 9 }));
        Assert.Throws<ArgumentException>(() => database.Wii.SaveChannel(game, WiiPart.Icon, WiiLook.Default with { Show = (WiiShow)9 }));

        int version = database.Wii.Version;
        database.Wii.SaveChannel(game, WiiPart.Icon, null);
        Assert.NotEqual(version, database.Wii.Version);
        Assert.Equal((game, WiiPart.Banner), Assert.Single(database.Wii.Channels()).Key);

        // What a version with downloaded animations left behind.
        using (var connection = database.Open())
        using (var old = connection.CreateCommand())
        {
            old.CommandText = $"INSERT INTO wii_channels(game_id, part, media, provider, look) VALUES({other}, 1, 'x.webp', 'steam', '{{\"Zoom\":2,\"Logo\":true}}'), ({other}, 2, NULL, '', '{{\"Zoom\":2,\"Logo\":true}}');";
            old.ExecuteNonQuery();
        }
        Assert.False(database.Wii.Channels().ContainsKey((other, WiiPart.Icon)));
        Assert.Equal((2f, null), (database.Wii.Channels()[(other, WiiPart.Banner)].Zoom, database.Wii.Channels()[(other, WiiPart.Banner)].Show));
        database.Wii.SaveChannel(other, WiiPart.Icon, WiiLook.Default);
        Assert.True(database.Wii.Channels().ContainsKey((other, WiiPart.Icon)));
    }

    [Fact]
    public void TheCropFillsTheFrameAndNeverLeavesThePicture()
    {
        // A very wide picture in the square of the menu: whole height, a part of its width, at the right end.
        var (x, y, width, height) = (WiiLook.Default with { X = 1 }).Crop(1920 / 620f, 288 / 158f);
        Assert.Equal((0f, 1f), (y, height));
        Assert.Equal(1, x + width, 4);
        Assert.Equal(288 / 158f, width / height * (1920 / 620f), 3);
        // A tall one uses its whole width; the zoom takes the same share of both sides.
        (x, y, width, height) = (WiiLook.Default with { Zoom = 2 }).Crop(0.5f, 2);
        Assert.Equal((0.5f, 0.125f, 0.25f), (width, height, x));
        Assert.Equal(0.4375f, y, 4);
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
