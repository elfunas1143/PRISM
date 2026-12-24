using System.Text;
using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class SteamTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-steam-test-");

    [Fact]
    public void ReadsSeveralLibrariesAndFiltersNonGamesWithoutGuessingUnknownTypes()
    {
        string main = Path.Combine(_temp.FullName, "Steam");
        string extra = Path.Combine(_temp.FullName, "Otro disco");
        Configure(main, extra);
        Manifest(main, 60, "Primer juego", "First");
        Manifest(extra, 61, "Herramienta", "Tool");
        Manifest(extra, 62, "Juego sin clasificar", "Unknown");
        Manifest(extra, 63, "Segundo juego", "Second");
        Manifest(main, 64, "Descarga pendiente", "Pending", flags: 2);
        Manifest(extra, 65, "Carpeta inválida", "..", makeFolder: false);
        WriteAppInfo(main, (60, "game"), (61, "Tool"), (63, "Game"), (64, "game"), (65, "game"));

        var scan = SteamScanner.Scan(main);
        Assert.False(scan.Complete);
        Assert.Equal(1, scan.Unclassified);
        Assert.Equal(1, scan.OtherApps);
        Assert.Equal(new uint[] { 60, 63 }, scan.Games.Select(game => game.AppId));
        Assert.StartsWith(extra, scan.Games[1].Folder);
    }

    [Fact]
    public void ImportsOnlyTheChosenGamesAndKeepsTheOnesAlreadyInTheLibrary()
    {
        string main = Path.Combine(_temp.FullName, "Steam");
        Configure(main, Path.Combine(_temp.FullName, "Other"));
        Manifest(main, 60, "First game", "First");
        Manifest(main, 61, "Second game", "Second");
        WriteAppInfo(main, (60, "game"), (61, "game"));
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        database.Profiles.CreateAndActivate("Test", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid), MetadataMode.Automatic);

        Assert.Empty(database.Steam.KnownGames());
        Assert.Equal(1, database.Steam.Import(main, false, new HashSet<uint> { 61 }).Added);
        Assert.Equal("Second game", Assert.Single(database.Library.ListPage().Entries).Title);
        Assert.Equal(new uint[] { 61 }, database.Steam.KnownGames());
        // Choosing another one later leaves the first in place.
        Assert.Equal(1, database.Steam.Import(main, false, new HashSet<uint> { 60 }).Added);
        Assert.Equal(2, database.Library.ListPage().Entries.Count);
        Assert.All(database.Library.ListPage().Entries, entry => Assert.Equal(GameAvailability.Installed, entry.Availability));
    }

    [Fact]
    public void RefreshPreservesIdentityManualTitleAndHistoryAcrossMoveAndUninstall()
    {
        string main = Path.Combine(_temp.FullName, "Steam");
        string extra = Path.Combine(_temp.FullName, "Other");
        Configure(main, extra);
        string manifest = Manifest(main, 60, "Steam game", "Original");
        WriteAppInfo(main, (60, "game"), (61, "game"));
        string databasePath = Path.Combine(_temp.FullName, "launcher.sqlite");
        var database = new LauncherDatabase(databasePath);
        database.Profiles.CreateAndActivate("Test", new(LauncherLanguage.English, LauncherInterface.Grid, LauncherInterface.Grid), MetadataMode.Automatic);

        Assert.Equal(1, database.Steam.Import(main, true).Added);
        var entry = Assert.Single(database.Library.ListPage().Entries);
        Assert.Equal(entry, Assert.Single(database.Library.ListPage(source: GameSource.Steam).Entries));
        Assert.Empty(database.Library.ListPage(source: GameSource.Cloud).Entries);
        Assert.Equal(GameSource.Steam, entry.Source);
        Assert.Equal(GameAvailability.Installed, entry.Availability);
        Assert.Equal(60U, entry.SteamAppId);
        Assert.Equal(MetadataState.Waiting, database.Metadata.Review(entry.Id)!.State);
        database.Library.UpdateTitle(entry.Id, "Edited by user");
        database.Metadata.SaveDetails(entry.Id, new(Description: "My notes"));
        File.Delete(manifest);
        Manifest(extra, 60, "Name from Steam", "Moved");
        var reopened = new LauncherDatabase(databasePath);
        Assert.True(reopened.Steam.RefreshIfEnabled());
        var moved = Assert.Single(reopened.Library.ListPage().Entries);
        Assert.Equal(entry.Id, moved.Id);
        Assert.Equal("Edited by user", moved.Title);
        Assert.StartsWith(extra, moved.InstallPath);
        Assert.Equal("My notes", reopened.Metadata.GetDetails(entry.Id).Description);

        File.Delete(Path.Combine(extra, "steamapps", "appmanifest_60.acf"));
        string incomplete = Path.Combine(main, "steamapps", "libraryfolders.vdf");
        File.WriteAllText(incomplete, "\"libraryfolders\" { \"0\"");
        Assert.True(reopened.Steam.RefreshIfEnabled());
        Assert.Equal(GameAvailability.Installed, Assert.Single(reopened.Library.ListPage().Entries).Availability);
        Configure(main, extra);
        Assert.True(reopened.Steam.RefreshIfEnabled());
        Assert.Equal(GameAvailability.NotInstalled, Assert.Single(reopened.Library.ListPage().Entries).Availability);
        reopened.Steam.DisableAutoRefresh();
        Manifest(extra, 61, "Another game", "Another");
        Assert.False(reopened.Steam.RefreshIfEnabled());
        Assert.Single(reopened.Library.ListPage().Entries);
        reopened.Steam.CheckKnownInstallations();
        Assert.Single(reopened.Library.ListPage().Entries);
        Assert.Equal(1, reopened.Steam.Import(main, false).Added);
        Assert.Equal(2, reopened.Library.ListPage().Entries.Count);
    }

    [Fact]
    public void FindsSteamArtworkLayoutsAndOnlyCopiesToEmptyResourceSlots()
    {
        string root = Path.Combine(_temp.FullName, "Steam");
        Configure(root);
        Manifest(root, 60, "Game", "Game");
        WriteAppInfo(root, (60, "game"));
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "artwork.sqlite"));
        database.Steam.Import(root, false);
        long game = Assert.Single(database.Library.ListPage().Entries).Id;
        string cache = Directory.CreateDirectory(Path.Combine(root, "appcache", "librarycache")).FullName;
        string folder = Directory.CreateDirectory(Path.Combine(cache, "60", new string('a', 40))).FullName;
        File.WriteAllBytes(Path.Combine(folder, "library_hero.jpg"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(cache, "60_icon.png"), [5, 6]);
        File.WriteAllBytes(Path.Combine(cache, "61_icon.png"), [7, 8]);
        string custom = Path.Combine(root, "custom.jpg");
        File.WriteAllBytes(custom, [20, 21]);
        database.Resources.Import(game, ResourceKind.Background, custom);

        var art = SteamArtwork.Find(root, 60);
        Assert.Equal(2, art.Count);
        Assert.Equal(1, database.Resources.ImportSteamArtwork(game, 60, root, art));
        Assert.Equal(new byte[] { 5, 6 }, database.Resources.ReadPresentationImage(game, ResourceKind.Icon)!.Bytes);
        Assert.Equal(new byte[] { 20, 21 }, database.Resources.ReadPresentationImage(game, ResourceKind.Background)!.Bytes);
        Assert.Equal(0, database.Resources.ImportSteamArtwork(game, 60, root, art));
        Assert.Throws<InvalidOperationException>(() => database.Resources.ImportSteamArtwork(game, 61, root, SteamArtwork.Find(root, 61)));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(folder, "library_hero.jpg")));
    }

    [Fact]
    public void RegionalVariantsPrecedeGenericAndOtherMarketsAcrossCacheLayouts()
    {
        string root = Path.Combine(_temp.FullName, "Steam");
        string cache = Directory.CreateDirectory(Path.Combine(root, "appcache", "librarycache")).FullName;
        string game = Directory.CreateDirectory(Path.Combine(cache, "60")).FullName;
        string hashed = Directory.CreateDirectory(Path.Combine(game, new string('b', 40))).FullName;
        string generic = Path.Combine(game, "library_hero.jpg");
        string spain = Path.Combine(cache, "60_library_hero_spanish.jpg");
        string latam = Path.Combine(hashed, "library_hero_latam_2x.jpg");
        string oppositeSuffix = Path.Combine(game, "library_hero_2x_latam.jpg");
        foreach (string path in new[] { generic, spain, latam, oppositeSuffix })
            File.WriteAllBytes(path, [1, 2, 3]);

        var spanish = SteamArtwork.Find(root, 60, ArtworkRegion.Spain);
        Assert.Equal(new[] { ArtworkRegion.Spain, ArtworkRegion.Any, ArtworkRegion.LatinAmerica, ArtworkRegion.LatinAmerica },
            spanish.Select(item => item.Region));
        Assert.Equal(spain, spanish[0].Path);
        var latin = SteamArtwork.Find(root, 60, ArtworkRegion.LatinAmerica);
        Assert.Equal(new[] { oppositeSuffix, latam, generic, spain }, latin.Select(item => item.Path));
        Assert.Equal(generic, SteamArtwork.Find(root, 60, ArtworkRegion.Japan)[0].Path);
        Assert.Equal(generic, SteamArtwork.Find(root, 60)[0].Path);
    }

    [Fact]
    public void ReadsProductTypeFromAShardWithoutImportingOtherProductTypes()
    {
        string main = Path.Combine(_temp.FullName, "Steam");
        Configure(main);
        Manifest(main, 1, "First", "First");
        Manifest(main, 2, "DLC", "DLC");
        WriteShard(main, 1, 0xB7, 1);
        WriteShard(main, 2, 0x06, 32);
        var scan = SteamScanner.Scan(main);
        Assert.True(scan.Complete);
        Assert.Equal(1, scan.OtherApps);
        Assert.Equal(1U, Assert.Single(scan.Games).AppId);
    }

    private static void Configure(string main, params string[] extras)
    {
        string[] roots = [main, .. extras];
        foreach (var root in roots)
            Directory.CreateDirectory(Path.Combine(root, "steamapps"));
        string entries = string.Join("\n", roots.Select((root, index) => $"\"{index}\" {{ \"path\" \"{root.Replace("\\", "\\\\")}\" }}"));
        File.WriteAllText(Path.Combine(main, "steamapps", "libraryfolders.vdf"), $"\"libraryfolders\" {{ {entries} }}");
    }

    private static string Manifest(string root, uint app, string title, string folder, uint flags = 4, bool makeFolder = true)
    {
        string location = Path.Combine(root, "steamapps");
        if (makeFolder)
            Directory.CreateDirectory(Path.Combine(location, "common", folder));
        string file = Path.Combine(location, $"appmanifest_{app}.acf");
        File.WriteAllText(file, $"\"AppState\" {{ \"appid\" \"{app}\" \"name\" \"{title}\" \"StateFlags\" \"{flags}\" \"installdir\" \"{folder}\" }}");
        return file;
    }

    private static void WriteAppInfo(string root, params (uint Id, string Type)[] entries)
    {
        string cache = Path.Combine(root, "appcache");
        Directory.CreateDirectory(cache);
        using var binary = new BinaryWriter(File.Create(Path.Combine(cache, "appinfo.vdf")));
        binary.Write(0x07564429U);
        binary.Write(1U);
        binary.Write(0L);
        foreach (var (id, type) in entries)
        {
            using var data = new MemoryStream();
            using var tree = new BinaryWriter(data, Encoding.UTF8, leaveOpen: true);
            tree.Write((byte)0);
            tree.Write(0U);
            tree.Write((byte)0);
            tree.Write(1U);
            tree.Write((byte)1);
            tree.Write(2U);
            tree.Write(Encoding.UTF8.GetBytes(type + "\0"));
            tree.Write(new byte[] { 8, 8, 8 });
            tree.Flush();
            binary.Write(id);
            binary.Write((uint)(60 + data.Length));
            binary.Write(new byte[60]);
            binary.Write(data.ToArray());
        }
        binary.Write(0U);
        long table = binary.BaseStream.Position;
        binary.Write(3U);
        binary.Write(Encoding.UTF8.GetBytes("appinfo\0common\0type\0"));
        binary.BaseStream.Position = 8;
        binary.Write(table);
    }

    private static void WriteShard(string root, uint id, uint shard, uint type)
    {
        string cache = Path.Combine(root, "appcache", "appinfo");
        Directory.CreateDirectory(cache);
        using var binary = new BinaryWriter(File.Create(Path.Combine(cache, $"appinfo_{shard:x2}.vdf")));
        foreach (uint value in new[] { 0x0756442AU, 1U, shard, 256U, 1U, 57U, 0U, 0U, 0U, 0U, 0U })
            binary.Write(value);
        binary.Write(id);
        binary.Write(0U);
        binary.Write(0U);
        binary.Write(41U);
        binary.Write(new byte[37]);
        binary.Write(type);
    }

    public void Dispose() => _temp.Delete(recursive: true);
}
