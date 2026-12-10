using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class XmbTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-xmb-test-");

    [Fact]
    public void PreferencesValidateAndKeepTheBackgroundUntilUnused()
    {
        var (database, profile, _) = Library();
        var xmb = database.Xmb;
        Assert.Equal(XmbPreferences.Default, xmb.GetPreferences(profile));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, XmbPreferences.Default with { WaveColor = "nope" }));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, XmbPreferences.Default with { Representation = (XmbRepresentation)7 }));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, XmbPreferences.Default with { BackgroundImage = "missing.png" }));

        string image = Path.Combine(_temp.FullName, "sky.png");
        File.WriteAllBytes(image, Png());
        string background = database.GridMedia.Import(image);
        xmb.SavePreferences(profile, XmbPreferences.Default with
        {
            WaveColor = "#FF8800", BackgroundColor = "102030", BackgroundImage = background, Representation = XmbRepresentation.Booklet, Music = false
        });
        var stored = xmb.GetPreferences(profile);
        Assert.Equal(("ff8800", "102030", background, XmbRepresentation.Booklet, false),
            (stored.WaveColor, stored.BackgroundColor, stored.BackgroundImage, stored.Representation, stored.Music));
        Assert.Equal(0, database.GridMedia.PruneUnused());
        Assert.NotNull(database.GridMedia.PathOf(background));

        string backup = Path.Combine(_temp.FullName, "xmb" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        xmb.SavePreferences(profile, stored with { BackgroundImage = null });
        Assert.Null(database.GridMedia.PathOf(background));
        database.Backups.Restore(backup);
        Assert.Equal(background, xmb.GetPreferences(profile).BackgroundImage);
        database.Backups.Reset();
        Assert.Equal(XmbPreferences.Default, xmb.GetPreferences(database.Profiles.CreateAndActivate("Again", Settings)));
    }

    [Fact]
    public void GamesFollowTheGlobalRepresentationUnlessTheyHaveAnException()
    {
        var (database, profile, games) = Library();
        var xmb = database.Xmb;
        long other = database.Profiles.CreateAndActivate("Other", Settings);
        Assert.Equal(XmbRepresentation.Physical, xmb.Effective(profile, games["Alpha"]));

        xmb.SetException(profile, games["Alpha"], XmbRepresentation.None);
        xmb.SavePreferences(profile, xmb.GetPreferences(profile) with { Representation = XmbRepresentation.Booklet });
        Assert.Equal(XmbRepresentation.None, xmb.Effective(profile, games["Alpha"]));
        Assert.Equal(XmbRepresentation.Booklet, xmb.Effective(profile, games["Beta"]));
        // Exceptions belong to one profile.
        Assert.Equal(XmbRepresentation.Physical, xmb.Effective(other, games["Alpha"]));
        Assert.Throws<ArgumentOutOfRangeException>(() => xmb.SetException(profile, games["Beta"], (XmbRepresentation)5));

        xmb.SetException(profile, games["Alpha"], XmbRepresentation.Physical);
        Assert.Equal(XmbRepresentation.Physical, xmb.GetException(profile, games["Alpha"]));
        xmb.SetException(profile, games["Alpha"], null);
        Assert.Null(xmb.GetException(profile, games["Alpha"]));
        Assert.Equal(XmbRepresentation.Booklet, xmb.Effective(profile, games["Alpha"]));

    }

    [Fact]
    public void ThemesFollowTheMonthAndOldColoursBecomeTheUsersOwnTheme()
    {
        var (database, profile, _) = Library();
        var xmb = database.Xmb;
        Assert.Equal(XmbTheme.Monthly, xmb.GetPreferences(profile).Theme);
        var monthly = XmbPreferences.Default;
        var january = XmbThemes.Colors(monthly, new DateTime(2026, 1, 15, 13, 0, 0));
        var december = XmbThemes.Colors(monthly, new DateTime(2026, 12, 15, 13, 0, 0));
        var night = XmbThemes.Colors(monthly, new DateTime(2026, 12, 15, 1, 0, 0));
        Assert.NotEqual(january, december);
        Assert.Equal(december.Wave, night.Wave);
        Assert.True(Luminance(night.Background) < Luminance(december.Background), "the monthly background is darker at night");
        Assert.Equal(("5fc4e8", "0b1d2e"), XmbThemes.Colors(monthly with { Theme = XmbTheme.Classic }, DateTime.Now));
        Assert.Equal(("ff8800", "102030"), XmbThemes.Colors(monthly with { Theme = XmbTheme.Custom, WaveColor = "ff8800", BackgroundColor = "102030" }, DateTime.Now));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, monthly with { Theme = (XmbTheme)9 }));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, monthly with { Brightness = 20 }));
        Assert.Throws<ArgumentException>(() => xmb.SavePreferences(profile, monthly with { SoundVolume = 101 }));
        xmb.SavePreferences(profile, monthly with { Theme = XmbTheme.Dark, Brightness = 120, Sounds = false, SoundVolume = 30 });
        Assert.Equal((XmbTheme.Dark, 120, false, 30), xmb.GetPreferences(profile) is var saved ? (saved.Theme, saved.Brightness, saved.Sounds, saved.SoundVolume) : default);

        // Colours saved before R6 (no theme in the stored settings) keep showing as the user's own theme.
        using (var connection = database.Open())
        using (var command = new Microsoft.Data.Sqlite.SqliteCommand("UPDATE xmb_preferences SET settings=$json WHERE profile_id=$profile;", connection))
        {
            command.Parameters.AddWithValue("$json", "{\"WaveColor\":\"ff8800\",\"BackgroundColor\":\"102030\",\"Representation\":0,\"Music\":true}");
            command.Parameters.AddWithValue("$profile", profile);
            command.ExecuteNonQuery();
        }
        Assert.Equal(XmbTheme.Custom, xmb.GetPreferences(profile).Theme);

        static double Luminance(string hex) => Convert.ToInt32(hex[..2], 16) + Convert.ToInt32(hex[2..4], 16) + Convert.ToInt32(hex[4..], 16);
    }

    [Fact]
    public async Task PlatformLogosMatchTheirPlatformsAndDownloadOnlyPngFromCommons()
    {
        Assert.Equal("File:PlayStation 2 logo.svg", PlatformLogos.For("PlayStation 2")?.File);
        Assert.Equal("File:PlayStation 2 logo.svg", PlatformLogos.For("ps2")?.File);
        Assert.Equal("File:Nintendo GameCube Official Logo.svg", PlatformLogos.For("Nintendo GameCube")?.File);
        Assert.Equal("File:Windows logo - 2021.svg", PlatformLogos.For("Windows")?.File);
        Assert.Null(PlatformLogos.For("Mi colección"));
        Assert.Null(PlatformLogos.For(""));
        // Every alias belongs to one logo only.
        var aliases = PlatformLogos.All.SelectMany(logo => logo.Aliases).ToArray();
        Assert.Equal(aliases.Length, aliases.Distinct().Count());
        Assert.Equal("https://commons.wikimedia.org/wiki/File:PSP_Logo.svg", PlatformLogos.For("PSP")!.Page.ToString());

        byte[] png = Png();
        var requests = new List<Uri>();
        using var client = new HttpClient(new Routes(request =>
        {
            requests.Add(request.RequestUri!);
            return request.RequestUri!.Host == "commons.wikimedia.org"
                ? new StringContent("{\"query\":{\"pages\":[{\"title\":\"File:PSP Logo.svg\",\"imageinfo\":[{\"thumburl\":\"https://upload.wikimedia.org/psp.png\"}]}]}}")
                : new ByteArrayContent(png);
        }));
        string file = await PlatformLogos.DownloadAsync(client, PlatformLogos.For("PSP")!, _temp.FullName);
        Assert.Equal(png, File.ReadAllBytes(file));
        Assert.Contains("iiurlwidth=640", requests[0].Query);
        // Commons now serves its thumbnails from thumb.wikimedia.org (seen on 2026-12-09).
        using var thumbs = new HttpClient(new Routes(request => request.RequestUri!.Host == "commons.wikimedia.org"
            ? new StringContent("{\"query\":{\"pages\":[{\"imageinfo\":[{\"thumburl\":\"https://thumb.wikimedia.org/psp.png?utm_source=commons\"}]}]}}")
            : new ByteArrayContent(png)));
        Assert.Equal(png, File.ReadAllBytes(await PlatformLogos.DownloadAsync(thumbs, PlatformLogos.For("PSP")!, _temp.FullName)));

        using var wrongHost = new HttpClient(new Routes(request => request.RequestUri!.Host == "commons.wikimedia.org"
            ? new StringContent("{\"query\":{\"pages\":[{\"imageinfo\":[{\"thumburl\":\"https://example.com/psp.png\"}]}]}}")
            : new ByteArrayContent(png)));
        await Assert.ThrowsAsync<InvalidDataException>(() => PlatformLogos.DownloadAsync(wrongHost, PlatformLogos.For("PSP")!, _temp.FullName));
        using var notPng = new HttpClient(new Routes(request => request.RequestUri!.Host == "commons.wikimedia.org"
            ? new StringContent("{\"query\":{\"pages\":[{\"imageinfo\":[{\"thumburl\":\"https://upload.wikimedia.org/psp.png\"}]}]}}")
            : new StringContent("<html>")));
        await Assert.ThrowsAsync<InvalidDataException>(() => PlatformLogos.DownloadAsync(notPng, PlatformLogos.For("PSP")!, _temp.FullName));
    }

    [Fact]
    public void OriginalSoundsAreImportedByTheirNames()
    {
        Assert.Equal(XmbSoundCue.Cursor, XmbSoundFiles.CueOf("snd_cursor.wav"));
        Assert.Equal(XmbSoundCue.Confirm, XmbSoundFiles.CueOf("snd_decide.wav"));
        Assert.Equal(XmbSoundCue.Back, XmbSoundFiles.CueOf("snd_cancel.ogg"));
        Assert.Equal(XmbSoundCue.Options, XmbSoundFiles.CueOf("snd_option.wav"));
        Assert.Equal(XmbSoundCue.Launch, XmbSoundFiles.CueOf("snd_system_ok.wav"));
        Assert.Equal(XmbSoundCue.Error, XmbSoundFiles.CueOf("snd_system_ng.wav"));
        Assert.Equal(XmbSoundCue.Category, XmbSoundFiles.CueOf("snd_category_decide.mp3"));
        Assert.Equal(XmbSoundCue.Back, XmbSoundFiles.CueOf("Back.wav"));
        Assert.Null(XmbSoundFiles.CueOf("snd_cursor.txt"));
        Assert.Null(XmbSoundFiles.CueOf("1.wav"));
        Assert.Null(XmbSoundFiles.CueOf("readme.wav"));

        string source = Directory.CreateDirectory(Path.Combine(_temp.FullName, "ps3")).FullName;
        File.WriteAllBytes(Path.Combine(source, "snd_cursor.wav"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(source, "snd_decide.ogg"), [4]);
        File.WriteAllBytes(Path.Combine(source, "notes.txt"), [5]);
        File.WriteAllBytes(Path.Combine(source, "snd_cancel.wav"), []);
        string folder = XmbSoundFiles.Folder(Path.Combine(_temp.FullName, "data"));
        Assert.Equal([XmbSoundCue.Cursor, XmbSoundCue.Confirm], XmbSoundFiles.Import(source, folder));
        var installed = XmbSoundFiles.Installed(folder);
        Assert.Equal([1, 2, 3], File.ReadAllBytes(installed[XmbSoundCue.Cursor]));
        Assert.EndsWith("confirm.ogg", installed[XmbSoundCue.Confirm]);
        Assert.False(installed.ContainsKey(XmbSoundCue.Back));

        // A new import replaces the cue's file even with another format.
        File.Delete(Path.Combine(source, "snd_cursor.wav"));
        File.WriteAllBytes(Path.Combine(source, "snd_cursor.mp3"), [9]);
        XmbSoundFiles.Import(source, folder);
        Assert.EndsWith("cursor.mp3", XmbSoundFiles.Installed(folder)[XmbSoundCue.Cursor]);
        Assert.False(File.Exists(Path.Combine(folder, "cursor.wav")));
        Assert.Empty(XmbSoundFiles.Import(Directory.CreateDirectory(Path.Combine(_temp.FullName, "empty")).FullName, folder));
        XmbSoundFiles.Clear(folder);
        Assert.Empty(XmbSoundFiles.Installed(folder));
    }

    private sealed class Routes(Func<HttpRequestMessage, HttpContent> content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK) { RequestMessage = request, Content = content(request) });
    }

    [Fact]
    public void CategoriesArePlatformsThenCollectionsIndependentOfTheShelfOrder()
    {
        var (database, profile, games) = Library();
        long favorites = database.UserCollections.Create(profile, "Favoritos", null);
        database.UserCollections.Add(profile, favorites, games["Gamma"]);
        database.UserCollections.Add(profile, favorites, games["Alpha"]);
        database.UserCollections.Create(profile, "Windows y más", new GameFilter { Platforms = ["Windows"] });
        var rows = database.Shelves.Rows(profile);
        database.Shelves.MoveRow(profile, rows, 3, 0);
        database.Shelves.MoveGame(profile, database.Shelves.Rows(profile), ShelfStore.PlatformKey("PlayStation"), 0, 2);

        var categories = database.Xmb.Categories(profile);
        Assert.Equal(["PlayStation", "Windows", "Favoritos", "Windows y más"], categories.Select(row => row.Name).ToArray());
        Assert.Equal(["Alpha", "Beta", "Gamma"], categories[0].Games.Select(game => game.Title).ToArray());
        Assert.Equal(["Alpha", "Gamma"], categories[2].Games.Select(game => game.Title).ToArray());
        Assert.True(categories[3].Collection!.Automatic);
        Assert.Equal(["Delta"], categories[3].Games.Select(game => game.Title).ToArray());
    }

    [Fact]
    public void MusicIsReadWholeOrNotAtAll()
    {
        var (database, _, games) = Library();
        Assert.Null(database.Resources.ReadMusic(games["Alpha"]));
        string theme = Path.Combine(_temp.FullName, "Theme.OGG");
        byte[] bytes = Enumerable.Range(0, 4096).Select(value => (byte)value).ToArray();
        File.WriteAllBytes(theme, bytes);
        database.Resources.Import(games["Alpha"], ResourceKind.Music, theme);
        var music = database.Resources.ReadMusic(games["Alpha"]);
        Assert.NotNull(music);
        Assert.Equal(".ogg", music.Value.Extension);
        Assert.Equal(bytes, music.Value.Bytes);
    }

    private static readonly ProfileSettings Settings = new(LauncherLanguage.Spanish, LauncherInterface.Xmb, LauncherInterface.Xmb);

    private (LauncherDatabase Database, long Profile, Dictionary<string, long> Games) Library()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", Settings);
        string File(string name)
        {
            string path = Path.Combine(_temp.FullName, name);
            System.IO.File.WriteAllText(path, "game");
            return path;
        }
        database.Library.Import(new GameImport(GameSource.Rom, File("alpha.cue"), "PlayStation", Title: "Alpha"));
        database.Library.Import(new GameImport(GameSource.Rom, File("beta.cue"), "PlayStation", Title: "Beta"));
        database.Library.Import(new GameImport(GameSource.Rom, File("gamma.cue"), "PlayStation", Title: "Gamma"));
        database.Library.Import(new GameImport(GameSource.Windows, File("delta.exe"), "Windows", Title: "Delta"));
        return (database, profile, database.Library.ListAll(profile).ToDictionary(game => game.Title, game => game.Id));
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
