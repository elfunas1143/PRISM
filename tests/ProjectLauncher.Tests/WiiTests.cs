using System.Net;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class WiiTests : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("project-launcher-wii-");
    private string Database => Path.Combine(_directory.FullName, "data.sqlite");
    private static readonly ProfileSettings Alone = new(LauncherLanguage.Spanish, LauncherInterface.Wii, LauncherInterface.Wii);
    // Five frames of a test card, 64 x 32, made with ffmpeg.
    private static readonly byte[] WebP = Convert.FromBase64String("UklGRkoFAABXRUJQVlA4WAoAAAACAAAAPwAAHwAAQU5JTQYAAAD/////AABBTk1GDgIAAAAAAAAAAD8AAB8AAMgAAAJWUDgg9gEAAFAOAJ0BKkAAIAA+jTyVR6UjoiEwG/wAoBGJbADBD1DBD4n+J/6c87xt53E/Vz+AYr7EAeoh/d+oB5gP1p/wHAAf3b+3daB6AHSfftn6ON3c/YOdv8HWlb9mMpSsr+ONNcR0H5+1NCpnqEMoDZ3/sw2hbVmDkgCT/gbwDgD+/hTSMro02TlOyGj1QQNhu4JNmq0JV5cCOsa0r0/0S+fkjoHqQO16Bf+aKR73ue4/0tDC9CP7YhhQtr+UL3389L//xxRStwwgFa5PCZdb/xw///F/JR/PRyKMJ7h65faXNx/vW/U5JaBSbdzGPCPzUqrgSnTfbc/8vovR7Ts8rv7Vk/5NiiFt8xDJwYnjF9scHLMB0HzuVgIZ99ZElcxnuIA6leO7eisEerZmLc4qs4jpUI+v/0izU8DPRll6uXzmP6MDR//jnvCeXDaC0Pfe+MjCl/8r3xVYz1tartiw/RXzFD8JV3VDJnSXvhmjjufLwy7//XC+Oz+zSxbH8/waI1PnWM+iLaFlpRb//ztTtzT+Nf1sJUHX9yxGiosieZnyFHYzz0O7obAzreHT/9czD1kMH8OGk/VrOC79Z370ZOfXkSaVTkiTZYNyq69d7dF1dZg+iRNgjwUDgg2J2+eZp80ll129011CiPQtxu+33WzQH/op7m0AAABBTk1GugAAAAAAAAwAAD8AAAQAAMgAAABWUDggogAAAPQHAJ0BKkAABQA+kTqYR4MAgAABIJbACdMoRwN4h+Gf7Vf2DnDNO+3f7M5QJxn/qv4B+QG//rA0k/ovTYDniuoFFmvs2+doQAD2uoBKLGgjf/TLAVEd7D8/+Zb4zgLkc36tSAY93DsqT6RQOCH7P3/UugNpouxxyYmWjdPgb3EN7zd8WnaE2qZJzljKrRKbHNcwqthb6xiccyIKcgkPuutwAEFOTUa+AAAAAAAADAAAPwAABAAAyAAAAFZQOCCmAAAA9AcAnQEqQAAFAD6ROphHgwCAAAEglsAJ0yhHA3gH4YfkZzhmgXaXJA/APyD/b/cBwW///WDMFM+ViR8bEf+/xOYfbGk839MAAP5rc/NXFO3USPn/16ePiMjAY//BALqkc8apinBNL4eBgZQuRhlq87ftwR+HLM4femt4n9ElaOd4lPQD3MafeuUNAnxGO1khW/6mDdiTcQ/lvz11VywCMTTdzX/gAEFOTUa6AAAAAAAADAAAPwAABAAAyAAAAFZQOCCiAAAANAcAnQEqQAAFAD6RPJhHgwCAAAEglsAJ0yhHA3mH4n/iTzhm0/cbJA/AP2D+zfwD+AftUApEAzif4/zC9AcxX2fmAP7rsiYdn0iW/9qbhwd0fC/v4SSfTeMubne/IHydPkD7d7wjDNB3u/scss5PQQscRnmirAHS8ftvw2Fn2MNufGtOcCLos8BTdgiC1PHo6vxXZUBJTd+KQsVcCfoJAAAAQU5NRr4AAAAAAAAMAAA/AAAEAADIAAAAVlA4IKYAAACUBgCdASpAAAUAPok0l0eDf6qAAAEQlsAJ0yhHO3mf4gfirzhm0/cbJA+afxBu4ACQ1CLgWfwnlaIXZFYAAP72beXAPBI2//cRPAkDUqQy36ZzCB/4v+5QJdnLEPnngN6acLQhY4F9cM+bYLlw4xKlR9859WwHrSTMKxQtDx5b6tQm6H5RMCd1mTufKJwJ3WVGuUtr5r+DQ+dc1+3wlmtYLr15YPAA");
    private static readonly byte[] Apng = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAEAAAAAgCAIAAAAt/+nTAAAACXBIWXMAAAABAAAAAQBPJcTWAAAACGFjVEwAAAAFAAAAAEGtT2AAAAAaZmNUTAAAAAAAAABAAAAAIAAAAAAAAAAAAAEABQAA+vf+6wAAAP1JREFUeJztmLsOwjAMRa8lS3SjIysbnwl/ycjYkW5lMmqLgNAYpS85iXrkpW7s2LGTwQQF8elJRMhvoKihGajr6bXRr15Zz4ret+XA6XoIUeB2HGH0o3LgOKMPz2FEC8UJR3v8gUXIvQJkevwhRci9AvHDkfdPjxBBCWZrIWsYicNIHDaPYCZbAtawdQBz2RKwhq0DmEvWCUjwaGBtSNQ4uP1xUEVqavao8JGzOJ8V8ED5xwVhYOBKUTsGl4GLHe5CV80+6xZKAkbiMBKH21lqfx9c3re+AI5fb8CU4W5/GZX1DXDrxOu/ewZLoBScplfA6j2lpWajJjkEHtkTO6JuXurAp/IAAAAaZmNUTAAAAAEAAABAAAAABQAAAAAAAAAYAAEABQAAjvdGgwAAAEVmZEFUAAAAAnicY/xvzMAggR195WF4wYAP/WEQxqmZQYLhrwh+/dxf8GgGIRaGt/j0M79hkGBgYRjigGWIu59h1AMDDQDm9iQsEMdyDwAAABpmY1RMAAAAAwAAAEAAAAAFAAAAAAAAABgAAQAFAABjYZVqAAAARWZkQVQAAAAEeJxj/J/GwCCBjj5xMrxgwIf+M4hh0QZHvwTx6+f7jkczgwQDAyPDK3z62d7DlbIwDHHAMsTdzzDqgYEGAFKtJF9FCTrBAAAAGmZjVEwAAAAFAAAAQAAAAAUAAAAAAAAAGAABAAUAAI6r5xAAAABHZmRBVAAAAAZ4nGP8P5OBQQKB3rMxvGDAiV4xMKKoxkTf+fDpf8Eg+AuffjGG//g0M7xg4PyEpoeFYYgDliHufoZRDww0AABfVSSSyembcQAAABpmY1RMAAAABwAAAEAAAAAFAAAAAAAAABgAAQAFAABjPTT5AAAAR2ZkQVQAAAAIeJxj/H+GgUEChN4wM7xgwIneMrBA1eFCX7jx6X/BIPIXn35hhj/4NDO8YOD5ilUnC8MQByxD3P0Mox4YaAAAyv0kxbiScwcAAAAASUVORK5CYII=");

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
        var look = new WiiPreferences { Colour = WiiColour.Pink, Dark = true, Clock24 = true, Names = false, Motion = WiiMotion.Selected, Music = false, Sounds = false, Hand = WiiHand.Green };
        database.Wii.SaveOrder(profile, ["disc", "g4", "music", "g4"]);
        database.Wii.SavePreferences(profile, look);
        Assert.Equal(look, database.Wii.GetPreferences(profile));
        Assert.Equal(["disc", "g4", "music"], database.Wii.GetOrder(profile));
        Assert.Throws<ArgumentException>(() => database.Wii.SavePreferences(profile, look with { Hand = (WiiHand)7 }));

        var day = new DateOnly(2026, 12, 24);
        long note = database.Wii.AddNote(profile, day, "  Seguir con Celeste ");
        Assert.Equal("Seguir con Celeste", Assert.Single(database.Wii.Notes(profile, day.AddDays(-3), day)).Text);
        Assert.Empty(database.Wii.Notes(profile, day.AddDays(1), day.AddDays(9)));
        Assert.Throws<ArgumentException>(() => database.Wii.AddNote(profile, day, " "));
        database.Wii.RemoveNote(profile, note);
        Assert.Empty(database.Wii.Notes(profile, day, day));
    }

    [Fact]
    public void AChannelKeepsItsAnimationItsCropAndItsLogoAndTheUnusedFilesGo()
    {
        var database = new LauncherDatabase(Database);
        database.Profiles.CreateAndActivate("Ana", Alone);
        long game = Game(database, "Celeste");
        string icon = database.Wii.Import(WebP), banner = database.Wii.Import(Apng);
        Assert.EndsWith(".webp", icon);
        var look = new WiiLook { X = 0.7f, Zoom = 1.8f, Logo = true, LogoSize = 1.2f, LogoDelay = 2, Entrance = WiiEntrance.Drop, Rest = WiiRest.Shine };
        database.Wii.SaveChannel(new(game, WiiPart.Icon, icon, "steamgriddb", WiiLook.Default));
        database.Wii.SaveChannel(new(game, WiiPart.Banner, banner, "steam", look));
        Assert.Equal(look, database.Wii.Channel(game, WiiPart.Banner)!.Look);
        Assert.Equal(2, database.Wii.Channels().Count);
        Assert.Throws<ArgumentException>(() => database.Wii.SaveChannel(new(game, WiiPart.Icon, "../x.webp", "", WiiLook.Default)));
        Assert.Throws<ArgumentException>(() => database.Wii.SaveChannel(new(game, WiiPart.Icon, icon, "", WiiLook.Default with { Zoom = 9 })));
        Assert.Throws<InvalidDataException>(() => database.Wii.Import("not a picture at all"u8.ToArray()));

        database.Wii.RemoveChannel(game, WiiPart.Icon);
        // Fresh files wait an hour; the one in use stays whatever its age.
        Assert.NotNull(database.Wii.PathOf(icon));
        foreach (string file in Directory.GetFiles(database.Wii.Folder))
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-2));
        Assert.Equal(1, database.Wii.PruneUnused());
        Assert.Null(database.Wii.PathOf(icon));
        Assert.NotNull(database.Wii.PathOf(banner));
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnimatedPicturesComeApartIntoStillFiles(bool webp)
    {
        var frames = AnimatedImage.Split(webp ? WebP : Apng);
        Assert.NotNull(frames);
        Assert.Equal((64, 32), (frames.Width, frames.Height));
        Assert.True(frames.Frames.Count >= 2);
        Assert.Equal(1000, frames.Frames.Sum(frame => frame.DelayMilliseconds));
        Assert.All(frames.Frames, frame => Assert.Equal(webp ? ".webp" : ".png", ArtworkProviders.ImageExtension(frame.File)));
        // Each one is a still picture: taken apart again there is nothing to take.
        Assert.All(frames.Frames, frame => Assert.Null(AnimatedImage.Split(frame.File)));
        // A cut file keeps what it had.
        byte[] cut = (webp ? WebP : Apng)[..^120];
        Assert.InRange(AnimatedImage.Split(cut)!.Frames.Count, 1, frames.Frames.Count);
    }

    private sealed class Routes(Func<string, object?> answer) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            string url = request.RequestUri!.AbsoluteUri;
            lock (Asked)
                Asked.Add(url);
            var found = answer(url);
            return Task.FromResult(found is null ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = found is byte[] bytes ? new ByteArrayContent(bytes) : new StringContent((string)found) });
        }
    }

    private const string Trailers = """
        {"response":{"store_items":[{"trailers":{"highlights":[{"trailer_name":"Launch","screenshot_medium":"25/movie.jpg",
        "microtrailer":[{"filename":"50/a/microtrailer.webm"},{"filename":"50/a/microtrailer.mp4"}],
        "adaptive_trailers":[{"cdn_path":"50/a/dash_av1.mpd"},{"cdn_path":"50/a/hls_264_master.m3u8"}]},
        {"trailer_name":"Elsewhere","microtrailer":[{"filename":"https://example.com/x.webm"}]}]}}]}}
        """;

    [Fact]
    public async Task ClipsComeFromEverySourceAndThePresentationPrefersTheOnesWithTheName()
    {
        var routes = new Routes(url =>
            url.Contains("storesearch") ? """{"items":[{"type":"app","name":"Celeste Soundtrack","id":7},{"type":"app","name":"Celeste","id":504230}]}"""
            : url.Contains("GetItems") ? Trailers
            : url.Contains("/grids/steam/50?") ? """{"data":[{"id":1,"url":"https://cdn2.steamgriddb.com/grid/a.webp","thumb":"https://cdn2.steamgriddb.com/thumb/a.webm","width":920,"height":430,"author":{"name":"Ana"}},{"id":2,"url":"https://cdn2.steamgriddb.com/grid/b.png","thumb":"https://cdn2.steamgriddb.com/thumb/b.webm","width":512,"height":512}]}"""
            : url.Contains("/heroes/steam/50?") ? """{"data":[{"id":3,"url":"https://cdn2.steamgriddb.com/hero/c.webp","thumb":"https://cdn2.steamgriddb.com/thumb/c.webm","width":1920,"height":620}]}"""
            : null);
        using var client = new HttpClient(routes);
        IArtworkProvider[] enabled = [ArtworkProviders.Find("steamgriddb")!];
        var icons = await WiiClips.SearchAsync(client, enabled, new ArtworkQuery("Celeste", SteamAppId: 50), WiiPart.Icon, _ => "key");
        Assert.Equal([WiiSource.SteamGridDb, WiiSource.SteamGridDb, WiiSource.Steam, WiiSource.TrailerEnd], icons.Clips.Select(clip => clip.Source));
        Assert.Contains(routes.Asked, url => url.Contains("types=animated") && url.Contains("512x512"));
        Assert.Equal("https://video.akamai.steamstatic.com/store_trailers/50/a/microtrailer.webm", icons.Clips[2].Media.AbsoluteUri);

        var banners = await WiiClips.SearchAsync(client, enabled, new ArtworkQuery("Celeste", SteamAppId: 50), WiiPart.Banner, _ => "key");
        // The square one does not fit a presentation, and what carries the name goes first.
        Assert.Equal([(WiiSource.SteamGridDb, 920), (WiiSource.TrailerEnd, 0), (WiiSource.SteamGridDb, 1920), (WiiSource.Steam, 0)], banners.Clips.Select(clip => (clip.Source, clip.Width)));

        // Without a key SteamGridDB says so and the rest still answers; the Steam game is found by its name.
        var bare = await WiiClips.SearchAsync(client, enabled, new ArtworkQuery("Celeste"), WiiPart.Icon, _ => null);
        Assert.Equal(ProviderOutcomeKind.NeedsCredential, bare.Outcomes.Single(item => item.Provider == "steamgriddb").Kind);
        Assert.Equal(2, bare.Clips.Count);
        Assert.Contains(routes.Asked, url => url.Contains("GetItems") && url.Contains("504230"));
    }

    [Fact]
    public async Task TheEndOfATrailerIsJoinedFromItsLastPiecesAndStartsAtZero()
    {
        static byte[] Box(string kind, params byte[][] inside)
        {
            byte[] body = [.. inside.SelectMany(part => part)];
            byte[] size = BitConverter.GetBytes(body.Length + 8);
            Array.Reverse(size);
            return [.. size, .. System.Text.Encoding.ASCII.GetBytes(kind), .. body];
        }
        static byte[] Time(byte value) => [1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, value];
        static byte[] Piece(int number) => [.. Box("moof", Box("traf", Box("tfdt", Time((byte)(number * 10))))), .. Box("mdat", [(byte)number])];
        string pieces = string.Concat(Enumerable.Range(1, 9).Select(number => $"#EXTINF:3\nseg/{number}.m4s\n"));
        var routes = new Routes(url => url.EndsWith("master.m3u8") ? "#EXTM3U\n#EXT-X-STREAM-INF:BANDWIDTH=5,RESOLUTION=1920x1080,FRAME-RATE=30\nbig.m3u8\n#EXT-X-STREAM-INF:BANDWIDTH=2,RESOLUTION=1280x720,FRAME-RATE=30\nmid.m3u8\n"
            : url.EndsWith("mid.m3u8") ? $"#EXTM3U\n#EXT-X-MAP:URI=\"init.mp4\"\n{pieces}#EXT-X-ENDLIST"
            : url.EndsWith("init.mp4") ? Box("ftyp", "isom"u8.ToArray(), new byte[8])
            : url.EndsWith(".m4s") ? Piece(url[^5] - '0') : null);
        using var client = new HttpClient(routes);
        byte[] joined = await WiiClips.DownloadAsync(client, new(WiiSource.TrailerEnd, "", null, new Uri("https://video.akamai.steamstatic.com/store_trailers/50/a/hls_264_master.m3u8"), 0, 0));
        Assert.Equal(".mp4", WiiStore.Extension(joined));
        // Four pieces of three seconds: from the sixth, whose time is now zero, to the ninth.
        byte[] expected = [.. Box("ftyp", "isom"u8.ToArray(), new byte[8]), .. Enumerable.Range(0, 4).SelectMany(index =>
            Box("moof", Box("traf", Box("tfdt", Time((byte)(index * 10))))).Concat(Box("mdat", [(byte)(index + 6)])))];
        Assert.Equal(expected, joined);
        Assert.DoesNotContain(routes.Asked, url => url.EndsWith("5.m4s") || url.EndsWith("big.m3u8"));
    }

    public void Dispose() => _directory.Delete(recursive: true);
}
