using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class PhysicalFormatTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-physical-test-");

    [Fact]
    public void CatalogSharesEquivalentFormatsAndKeepsDifferentOnesApart()
    {
        Assert.Equal(PhysicalFormats.All.Count, PhysicalFormats.All.Select(format => format.Key).Distinct().Count());
        Assert.All(PhysicalFormats.All, format =>
        {
            Assert.True(format.Width > 0 && format.Height > 0 && format.Depth > 0);
            Assert.Equal(format.Media == PhysicalMedia.None, format.Capacity == 0);
        });
        string Proposed(string platform, string discs = "") =>
            PhysicalFormats.Propose(new GameEntry(1, GameSource.Rom, "game.bin", "Game", platform, ""), new GameDetails(DiscCount: discs)).Key;

        // Equivalent formats are shared across consoles.
        Assert.Equal("dvd-case", Proposed("PlayStation 2"));
        Assert.Equal("dvd-case", Proposed("Xbox"));
        Assert.Equal("bluray-game", Proposed("PS4"));
        Assert.Equal("bluray-game", Proposed("PlayStation 5"));
        // Same outer size, different structure: GameCube keeps its own model.
        Assert.Equal("gamecube-case", Proposed("Nintendo GameCube"));
        Assert.Equal("cd-jewel", Proposed("PlayStation"));
        Assert.Equal("cd-jewel-multi", Proposed("PlayStation", "3 discos"));
        Assert.Equal("cd-jewel", Proposed("psx", "1"));
        Assert.Equal("n64-box", Proposed("Nintendo 64"));
        Assert.Equal("switch-case", Proposed("Nintendo Switch"));
        // Switch 2 shares the Switch case; the colour tells them apart (grey Switch, red Switch 2).
        Assert.Equal("switch-case", Proposed("Nintendo Switch 2"));
        var nx = PhysicalFormats.Find("switch-case")!;
        Assert.NotEqual(PhysicalLooks.For(nx, "Nintendo Switch", "").Shell, PhysicalLooks.For(nx, "Nintendo Switch 2", "").Shell);
        Assert.Equal("b8242b", PhysicalLooks.For(nx, "Nintendo Switch 2", "").Shell);
        // Retro consoles (2026-12-13); Saturn and Dreamcast came in jewel cases.
        Assert.Equal("nes-box", Proposed("NES"));
        Assert.Equal("snes-box", Proposed("Super Nintendo"));
        Assert.Equal("neogeo-box", Proposed("Neo Geo"));
        Assert.Equal("sms-case", Proposed("Sega Master System"));
        Assert.Equal("genesis-case", Proposed("Mega Drive"));
        Assert.Equal("cd-jewel", Proposed("Sega Saturn"));
        Assert.Equal("cd-jewel-multi", Proposed("Dreamcast", "2"));
        Assert.Equal("gameboy-box", Proposed("Game Boy Color"));
        Assert.Equal("gba-box", Proposed("Game Boy Advance"));
        Assert.Equal("gamegear-box", Proposed("Sega Game Gear"));
        Assert.Equal("ds-case", Proposed("Nintendo DS"));
        // An unknown console is not guessed from a partial name.
        Assert.Equal(PhysicalFormats.VirtualCaseKey, Proposed("PlayStation Porta"));
        // R4: PSP and PS Vita have their own cases.
        Assert.Equal("psp-case", Proposed("PlayStation Portable"));
        Assert.Equal("vita-case", Proposed("PS Vita"));
        Assert.Equal(PhysicalMedia.Umd, PhysicalFormats.Find("psp-case")!.Media);
        Assert.Equal(PhysicalFormats.VirtualCaseKey, Proposed("Super Console"));
        Assert.Equal("dvd-case",
            PhysicalFormats.Propose(new GameEntry(1, GameSource.Windows, "game.exe", "Game", "PlayStation", ""), new GameDetails()).Key);

        Assert.Equal(1, PhysicalFormats.DiscCount(new GameDetails()));
        Assert.Equal(2, PhysicalFormats.DiscCount(new GameDetails(DiscCount: "2 (DVD)")));
        Assert.Equal(1, PhysicalFormats.DiscCount(new GameDetails(DiscCount: "doce")));
    }

    [Fact]
    public void ConsolesSharingAFormatKeepTheirOwnCaseColour()
    {
        PhysicalLook Look(string platform, string region = "") =>
            PhysicalLooks.For(PhysicalFormats.Propose(new GameEntry(1, GameSource.Rom, "game.bin", "Game", platform, ""), new GameDetails(Region: region)),
                platform, region);
        // The DVD case is one model for PS2, Xbox 360, Wii and Wii U, each in its own plastic.
        Assert.Equal("17181b", Look("PlayStation 2").Shell);
        Assert.Equal("1d2d63", Look("PlayStation 2", "Europe").Shell);
        Assert.Equal(ShellKind.Translucent, Look("Xbox 360").Kind);
        Assert.Equal("f3f3f1", Look("Wii").Shell);
        Assert.Equal("2a93c9", Look("Wii U").Shell);
        // PS4 and Xbox One share the console Blu-ray case: blue and green.
        Assert.Equal("2453a0", Look("PS4").Shell);
        Assert.Equal("2a8a3a", Look("Xbox One").Shell);
        Assert.Equal(ShellKind.Clear, Look("PlayStation").Kind);
        Assert.Equal(ShellKind.Clear, Look("PSP").Kind);
        Assert.Equal(ShellKind.Cardboard, Look("Nintendo 64").Kind);
        Assert.Equal("8d9096", Look("Nintendo Switch").Shell);
        // Every format has a look with valid colours.
        foreach (var format in PhysicalFormats.All)
        {
            var look = PhysicalLooks.For(format, "", "");
            foreach (string colour in new[] { look.Shell, look.Tray, look.Medium })
                Assert.Matches("^[0-9a-f]{6}$", colour);
        }
    }

    [Fact]
    public void DimensionsCarryTheirClassificationAndSource()
    {
        foreach (var format in PhysicalFormats.All)
        {
            // Only the virtual templates are designs; nothing physical is ever classified as one.
            Assert.Equal(format.Template is PhysicalTemplate.CodeCard or PhysicalTemplate.VirtualCase, format.DimensionSource == DimensionSource.Design);
            Assert.NotEqual(DimensionSource.Custom, format.DimensionSource);
            // A verified size always names a published reference.
            if (format.DimensionSource == DimensionSource.Verified)
                Assert.Contains("https://", format.SourceSpanish);
            Assert.Equal(format.SourceSpanish.Contains("https://"), format.SourceEnglish.Contains("https://"));
            Assert.Equal(format.SourceEnglish, format.Source(LauncherLanguage.English));
        }
        PhysicalFormat Get(string key) => PhysicalFormats.Find(key)!;
        // Sizes from the references: DS and 3DS cases are taller than wide, 3DS is thinner, Europe's DS case thicker.
        Assert.Equal((122f, 135f, 15f), (Get("ds-case").Width, Get("ds-case").Height, Get("ds-case").Depth));
        Assert.Equal(12f, Get("3ds-case").Depth);
        Assert.Equal((104f, 170f, 10f), (Get("switch-case").Width, Get("switch-case").Height, Get("switch-case").Depth));
        Assert.Equal(171.5f, Get("bluray-game").Height);
        // Estimates and contradicted sources are never presented as verified.
        foreach (string key in new[] { "pc-bigbox", "nes-box", "snes-box", "neogeo-box", "sms-case", "genesis-case", "gameboy-box", "gba-box", "gamegear-box", "ps3-case", "bluray-game", "gamecube-case", "cd-jewel-multi", "n64-box" })
            Assert.Equal(DimensionSource.Approximate, Get(key).DimensionSource);
    }

    [Fact]
    public void RegionAndPackagingIdentifyDistinctCases()
    {
        string Format(string console, string region, string edition) => PhysicalFormats.Propose(
            new GameEntry(1, GameSource.Rom, "game", "Game", console, edition), new GameDetails(Region: region)).Key;
        Assert.Equal("cd-jewel", Format("PS1", "NTSC-U", ""));
        // The long box was retired (2026-12-12): a long box edition and an old choice take the jewel case.
        Assert.Equal("cd-jewel", Format("PS1", "NTSC-U", "Long Box"));
        Assert.Null(PhysicalFormats.Find(PhysicalFormats.RetiredLongBox));
        Assert.Equal("cd-jewel", PhysicalFormats.Current(PhysicalFormats.RetiredLongBox, 1));
        Assert.Equal("cd-jewel-multi", PhysicalFormats.Current(PhysicalFormats.RetiredLongBox, 2));
        // R4.2: the PlayStation jewel case is shared by every region; the region stays in the metadata.
        Assert.Equal("cd-jewel", Format("PS1", "Europa", ""));
        Assert.Equal("cd-jewel", Format("PlayStation", "Japan", ""));
        Assert.Null(PhysicalFormats.Find(PhysicalFormats.RetiredPalJewel));
        // Retired at the user's request (2026-12-13): the Japanese GameCube case and the SteelBooks.
        Assert.Equal("gamecube-case", Format("GameCube", "Japón", ""));
        Assert.Equal("gamecube-case", PhysicalFormats.Current(PhysicalFormats.RetiredJapaneseGameCube, 1));
        Assert.Equal("switch-case", PhysicalFormats.Current(PhysicalFormats.RetiredSwitchSteelBook, 1));
        Assert.All(new[] { PhysicalFormats.RetiredJapaneseGameCube, PhysicalFormats.RetiredSwitchSteelBook, PhysicalFormats.RetiredDiscSteelBook },
            key => Assert.Null(PhysicalFormats.Find(key)));
        Assert.Equal("ds-case", Format("DS", "Europe", ""));
        Assert.Equal("ds-case", PhysicalFormats.Current(PhysicalFormats.RetiredEuropeanDs, 1));
        Assert.Equal("ds-case", Format("Nintendo DS", "USA", ""));
        Assert.Equal("3ds-case", Format("Nintendo 3DS", "Europe", ""));
        Assert.Equal("gamecube-case", Format("GameCube", "PAL", ""));
        // Two discs need the multi-disc case in every region.
        string Discs(string region) => PhysicalFormats.Propose(new GameEntry(1, GameSource.Rom, "game", "Game", "PS1", ""),
            new GameDetails(Region: region, DiscCount: "2")).Key;
        Assert.Equal("cd-jewel-multi", Discs("NTSC-U"));
        Assert.Equal("cd-jewel-multi", Discs("PAL"));
        Assert.Equal("cd-jewel", Format("PC", "", "Jewel case"));
        // A Windows game takes the DVD case by default (2026-12-18) unless its edition names another PC package.
        string Windows(string edition) => PhysicalFormats.Propose(new GameEntry(1, GameSource.Windows, "game.exe", "Game", "PC", edition), new GameDetails()).Key;
        Assert.Equal("dvd-case", Windows(""));
        Assert.Equal("pc-bigbox", Windows("Big Box"));
        Assert.Equal("switch-case", Format("Switch", "JP", "SteelBook"));
        Assert.Equal("bluray-game", Format("PS5", "", "SteelBook Edition"));
        Assert.Equal("pc-bigbox", Format("PC", "", "Big Box"));
        Assert.Equal("dvd-case", Format("PC", "", "DVD"));
        Assert.All(PhysicalFormats.All, format => Assert.False(string.IsNullOrWhiteSpace(format.SourceSpanish) || string.IsNullOrWhiteSpace(format.SourceEnglish)));
    }

    [Fact]
    public void RetiredPalJewelChoicesMoveToTheSharedJewelCase()
    {
        string path = Path.Combine(_temp.FullName, "retired.sqlite");
        long single, multi;
        {
            using var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={path};Pooling=False;Foreign Keys=True");
            connection.Open();
            using (var transaction = connection.BeginTransaction(deferred: false))
            {
                LauncherDatabase.Migrate(connection, transaction, LauncherDatabase.SchemaVersion - 8);
                transaction.Commit();
            }
            long Game(string name)
            {
                using var insert = new Microsoft.Data.Sqlite.SqliteCommand($"INSERT INTO games(source, location, location_key, title, title_key, platform, platform_key, edition, edition_key) VALUES(2, 'C:/{name}.cue', 'c:/{name}.cue', '{name}', '{name}', 'PlayStation', 'playstation', '', '') RETURNING id;", connection);
                return (long)insert.ExecuteScalar()!;
            }
            single = Game("one");
            multi = Game("two");
            using var rows = new Microsoft.Data.Sqlite.SqliteCommand($$"""
                INSERT INTO game_physical_formats(game_id, format) VALUES({{single}}, 'ps1-pal'), ({{multi}}, 'ps1-pal');
                INSERT INTO game_physical_dimensions VALUES({{single}}, 140, 128, 16);
                INSERT INTO game_metadata(game_id, details, manual_fields) VALUES({{multi}}, '{"DiscCount":"2 discos","Region":"Europe"}', 0);
                """, connection);
            rows.ExecuteNonQuery();
        }
        var database = new LauncherDatabase(path);
        var games = database.Library.ListAll(database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid)));
        var assigned = database.PhysicalFormats.AssignMany(games);
        // The choice stays manual, the custom dimensions and the region stay, and two discs get the multi-disc case.
        Assert.Equal(("cd-jewel", true, 140f), (assigned[single].Format.Key, assigned[single].Manual, assigned[single].Format.Width));
        Assert.Equal(("cd-jewel-multi", true, 2, "Europe"), (assigned[multi].Format.Key, assigned[multi].Manual, assigned[multi].MediaCount, assigned[multi].Region));
        Assert.Equal("cd-jewel-multi", PhysicalFormats.Current(PhysicalFormats.RetiredPalJewel, 3));
        Assert.Equal("dvd-case", PhysicalFormats.Current("dvd-case", 3));
    }

    [Fact]
    public void BoxesOfVariableSizeTakeTheProportionsOfTheirCover()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "fit.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        string exe = Path.Combine(_temp.FullName, "game.exe");
        File.WriteAllText(exe, "exe");
        database.Library.Import(new GameImport(GameSource.Windows, exe, "Windows", Title: "Fit"));
        var game = database.Library.ListAll(profile).Single();
        var formats = database.PhysicalFormats;
        string Cover(int width, int height)
        {
            string file = Path.Combine(_temp.FullName, $"cover-{width}x{height}.png");
            var bytes = new byte[64];
            new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10, 0, 0, 0, 13, (byte)'I', (byte)'H', (byte)'D', (byte)'R' }.CopyTo(bytes, 0);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(16), width);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32BigEndian(bytes.AsSpan(20), height);
            File.WriteAllBytes(file, bytes);
            return file;
        }
        // Without a cover the big box keeps its size; a Steam portrait cover (2:3) makes it as narrow as the cover.
        formats.Choose(game.Id, "pc-bigbox");
        Assert.Equal(180f, formats.Assign(game).Format.Width);
        database.Resources.Import(game.Id, ResourceKind.FrontCover, Cover(600, 900));
        var fitted = formats.Assign(game).Format;
        Assert.Equal((150f, 225f), (fitted.Width, fitted.Height));
        // The digital booklet already has the 2:3 shape; a big box scan (4:5) widens it.
        formats.Choose(game.Id, PhysicalFormats.CodeCardKey);
        Assert.Equal(100f, formats.Assign(game).Format.Width);
        database.Resources.Import(game.Id, ResourceKind.FrontCover, Cover(800, 1000));
        Assert.Equal(120f, formats.Assign(game).Format.Width);
        // Moulded cases keep their real size and custom dimensions always win.
        formats.Choose(game.Id, "dvd-case");
        Assert.Equal(135f, formats.Assign(game).Format.Width);
        // 2026-12-18: a DVD case narrows to a SteamGridDB 600 × 900 cover instead of cropping it, and never further.
        database.Resources.Import(game.Id, ResourceKind.FrontCover, Cover(600, 900));
        Assert.Equal(126.7f, formats.Assign(game).Format.Width);
        var dvd = PhysicalFormats.Find("dvd-case")!;
        Assert.Equal(126.7f, PhysicalFormats.FitToCover(dvd, 0.4f).Width);
        Assert.Same(dvd, PhysicalFormats.FitToCover(dvd, 135f / 190));
        formats.Choose(game.Id, "pc-bigbox", new PhysicalDimensions(190, 240, 50));
        Assert.Equal(190f, formats.Assign(game).Format.Width);
        // A console box follows its cover within a quarter of its own shape and never gets narrower than its cartridge.
        var nes = PhysicalFormats.Find("nes-box")!;
        Assert.Equal(127f, PhysicalFormats.FitToCover(nes, 0.71f).Width);
        Assert.Equal(127f, PhysicalFormats.FitToCover(nes, 0.2f).Width);
        Assert.InRange(PhysicalFormats.FitToCover(nes, 3f).Width, 158.6f, 158.9f);
    }

    [Fact]
    public void AssignmentFollowsMetadataAndManualChoice()
    {
        var database = new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));
        long profile = database.Profiles.CreateAndActivate("Main", new(LauncherLanguage.Spanish, LauncherInterface.Grid, LauncherInterface.Grid));
        string rom = Path.Combine(_temp.FullName, "epic.cue");
        File.WriteAllText(rom, "rom");
        database.Library.Import(new GameImport(GameSource.Rom, rom, "PlayStation", Title: "Epic"));
        var game = database.Library.ListAll(profile).Single();
        var formats = database.PhysicalFormats;

        var automatic = formats.Assign(game);
        Assert.Equal(("cd-jewel", 1, false), (automatic.Format.Key, automatic.MediaCount, automatic.Manual));
        database.Metadata.SaveDetails(game.Id, new GameDetails(DiscCount: "4"));
        Assert.Equal(("cd-jewel-multi", 4), (formats.Assign(game).Format.Key, formats.Assign(game).MediaCount));
        // The region travels with the assignment, so views without the metadata (the Shelf) colour PAL cases right.
        database.Metadata.SaveDetails(game.Id, new GameDetails(DiscCount: "4", Region: "Europe"));
        Assert.Equal("Europe", formats.AssignMany([game])[game.Id].Region);

        formats.Choose(game.Id, "dvd-case");
        var manual = formats.Assign(game);
        // The chosen format holds at most its capacity; the proposal stays available to go back to.
        Assert.Equal(("dvd-case", 2, true, "cd-jewel-multi"), (manual.Format.Key, manual.MediaCount, manual.Manual, manual.Proposed.Key));
        formats.Choose(game.Id, PhysicalFormats.CodeCardKey, new PhysicalDimensions(105, 151, 1.5f));
        Assert.Equal(DimensionSource.Custom, formats.Assign(game).Format.DimensionSource);
        Assert.Throws<ArgumentOutOfRangeException>(() => formats.Choose(game.Id, "pc-bigbox", new PhysicalDimensions(float.NaN, 150, 10)));
        Assert.Equal(0, formats.Assign(game).MediaCount);
        Assert.Throws<ArgumentException>(() => formats.Choose(game.Id, "floppy"));

        string backup = Path.Combine(_temp.FullName, "formats" + LauncherBackups.Extension);
        database.Backups.Export(backup);
        formats.Choose(game.Id, null);
        Assert.False(formats.Assign(game).Manual);
        database.Backups.Restore(backup);
        Assert.Equal(PhysicalFormats.CodeCardKey, formats.Assign(game).Format.Key);
        Assert.Equal(1.5f, formats.Assign(game).Format.Depth);

        // Custom dimensions also apply over the automatic proposal, keep the proposed format and are cleared with it.
        formats.Choose(game.Id, null, new PhysicalDimensions(200, 260, 60));
        var custom = formats.Assign(game);
        Assert.Equal((false, 200f, DimensionSource.Custom, "User"), (custom.Manual, custom.Format.Width, custom.Format.DimensionSource, custom.Format.SourceEnglish));
        Assert.Equal(custom.Proposed.Key, custom.Format.Key);
        formats.Choose(game.Id, null);
        Assert.NotEqual(DimensionSource.Custom, formats.Assign(game).Format.DimensionSource);
    }

    [Fact]
    public void DecorativeCodeIsStableAndMarked()
    {
        string code = PhysicalFormats.DecorativeCode(42);
        Assert.Equal(code, PhysicalFormats.DecorativeCode(42));
        Assert.NotEqual(code, PhysicalFormats.DecorativeCode(43));
        Assert.Matches("^PL-[ACEFHJKMNPRTWXY3479]{4}-[ACEFHJKMNPRTWXY3479]{4}-[ACEFHJKMNPRTWXY3479]{4}$", code);
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
