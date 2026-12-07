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
        Assert.Equal("ds-case", Proposed("Nintendo DS"));
        // An unknown console is not guessed from a partial name.
        Assert.Equal(PhysicalFormats.VirtualCaseKey, Proposed("PlayStation Portable"));
        Assert.Equal(PhysicalFormats.VirtualCaseKey, Proposed("Super Console"));
        Assert.Equal(PhysicalFormats.CodeCardKey,
            PhysicalFormats.Propose(new GameEntry(1, GameSource.Windows, "game.exe", "Game", "PlayStation", ""), new GameDetails()).Key);

        Assert.Equal(1, PhysicalFormats.DiscCount(new GameDetails()));
        Assert.Equal(2, PhysicalFormats.DiscCount(new GameDetails(DiscCount: "2 (DVD)")));
        Assert.Equal(1, PhysicalFormats.DiscCount(new GameDetails(DiscCount: "doce")));
    }

    [Fact]
    public void RegionAndPackagingIdentifyDistinctCases()
    {
        string Format(string console, string region, string edition) => PhysicalFormats.Propose(
            new GameEntry(1, GameSource.Rom, "game", "Game", console, edition), new GameDetails(Region: region)).Key;
        Assert.Equal("cd-jewel", Format("PS1", "NTSC-U", ""));
        Assert.Equal("ps1-longbox", Format("PS1", "NTSC-U", "Long Box"));
        Assert.Equal("ps1-pal", Format("PS1", "Europa", ""));
        Assert.Equal("gamecube-jp", Format("GameCube", "Japón", ""));
        Assert.Equal("ds-eu", Format("DS", "Europe", ""));
        Assert.Equal("switch-steelbook", Format("Switch", "JP", "SteelBook"));
        Assert.Equal("steelbook", Format("PS5", "", "SteelBook Edition"));
        Assert.Equal("pc-bigbox", Format("PC", "", "Big Box"));
        Assert.Equal("dvd-case", Format("PC", "", "DVD"));
        Assert.All(PhysicalFormats.All, format => Assert.False(string.IsNullOrWhiteSpace(format.Source)));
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
