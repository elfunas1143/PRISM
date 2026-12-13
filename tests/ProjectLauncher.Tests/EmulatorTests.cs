using ProjectLauncher.Core;
using Xunit;

namespace ProjectLauncher.Tests;

public sealed class EmulatorTests : IDisposable
{
    private readonly DirectoryInfo _temp = Directory.CreateTempSubdirectory("launcher-emulator-test-");
    private LauncherDatabase? _database;
    private LauncherDatabase Database => _database ??= new LauncherDatabase(Path.Combine(_temp.FullName, "launcher.sqlite"));

    [Fact]
    public void EveryCaseConsoleHasAProfileWithValidArguments()
    {
        Assert.All(RomPlatforms.All, platform =>
        {
            Assert.True(platform.Extensions.Count + platform.FileNames.Count > 0);
            Assert.Contains(RomPlatforms.Presets, preset => preset.Platforms.Contains(platform.Name));
            var game = new GameEntry(1, GameSource.Rom, @"C:\Games\x.iso", "x", platform.Name, "");
            Assert.NotEqual(PhysicalFormats.VirtualCaseKey, PhysicalFormats.Propose(game, new GameDetails()).Key);
        });
        string rom = @"C:\Games\My Game (USA).iso";
        Assert.All(RomPlatforms.Presets, preset =>
        {
            Assert.Equal(preset.Arguments, EmulatorStore.ValidateArguments(preset.Arguments));
            // The game reaches the emulator by its path, or by its set name (MAME).
            Assert.Contains(EmulatorStore.Expand(preset.Arguments, rom), argument => argument.Contains("My Game (USA)"));
            Assert.All(preset.Platforms, platform => Assert.NotNull(RomPlatforms.Find(platform)));
        });
        Assert.Equal("BLES00001", RomPlatforms.Find("PlayStation 3")!.TitleFor(@"C:\Games\BLES00001\PS3_GAME\USRDIR\EBOOT.BIN"));
        Assert.Null(RomPlatforms.Find("PlayStation")!.TitleFor(@"C:\Games\Game.cue"));
    }

    [Fact]
    public void RejectsInvalidEmulatorsAndKeepsOneDefaultPerPlatform()
    {
        var store = Database.Emulators;
        string emulator = Program("First emu");
        string text = Path.Combine(_temp.FullName, "text.exe");
        File.WriteAllText(text, "Synthetic file; never execute.");
        EmulatorPlatform[] console = [new("Console", false)];
        Assert.Throws<InvalidEmulatorException>(() => store.Save(null, new("", emulator, "{rom}", console)));
        Assert.Throws<InvalidEmulatorException>(() => store.Save(null, new("Relative", "emu.exe", "{rom}", console)));
        Assert.Throws<InvalidEmulatorException>(() => store.Save(null, new("Script", Path.ChangeExtension(emulator, ".bat"), "{rom}", console)));
        Assert.Throws<FileNotFoundException>(() => store.Save(null, new("Missing", Path.Combine(_temp.FullName, "none.exe"), "{rom}", console)));
        Assert.Throws<InvalidEmulatorException>(() => store.Save(null, new("Text", text, "{rom}", console)));
        Assert.Throws<InvalidEmulatorException>(() => store.Save(null, new("Quotes", emulator, "\"{rom}", console)));
        Assert.Throws<InvalidEmulatorException>(() => store.Save(null, new("Nothing", emulator, "{rom}", [])));
        Assert.Empty(store.List());

        long first = store.Save(null, new("First", emulator, "", [new("Console", false), new("Handheld", false)]));
        Assert.Equal("{rom}", store.Get(first)!.Arguments);
        Assert.All(store.Get(first)!.Platforms, platform => Assert.True(platform.IsDefault));
        Assert.Throws<InvalidEmulatorException>(() => store.Save(null, new("first", Program("Copy"), "{rom}", console)));

        long second = store.Save(null, new("Second", Program("Second emu"), "-f {rom}", [new("console", true)]));
        Assert.Equal([second, first], store.ForPlatform("CONSOLE").Select(item => item.Id));
        Assert.False(store.Get(first)!.Platforms.Single(platform => platform.Platform == "Console").IsDefault);
        Assert.True(store.Get(first)!.Platforms.Single(platform => platform.Platform == "Handheld").IsDefault);

        store.Delete(second);
        Assert.True(store.Get(first)!.Platforms.Single(platform => platform.Platform == "Console").IsDefault);
        store.Save(first, new("First renamed", emulator, "{rom}", [new("Handheld", true)]));
        Assert.Empty(store.ForPlatform("Console"));
        Assert.Equal("First renamed", Assert.Single(store.List()).Name);
        Assert.Throws<KeyNotFoundException>(() => store.Delete(999));
    }

    [Fact]
    public void ExpandsTemplatesIntoSeparateArgumentsWithoutAShell()
    {
        string rom = @"C:\Games\My Games\Space & Time (USA).sfc";
        Assert.Equal(["-L", @"cores\snes core.dll", rom, "--name=Space & Time (USA)", @"C:\Games\My Games"],
            EmulatorStore.Expand("-L \"cores\\snes core.dll\" {rom}  --name={romname} {romdir}", rom));
        Assert.Equal([rom], EmulatorStore.Expand("{ROM}", rom));
        Assert.Equal(["", "x"], EmulatorStore.Expand("\"\" x", rom));
        Assert.False(EmulatorStore.TrySplit("a \"b", out _));
        Assert.Throws<InvalidEmulatorException>(() => EmulatorStore.ValidateArguments("a\nb"));
    }

    [Fact]
    public void GamesUseTheirChoiceOrThePlatformDefaultWithArgumentsPerEmulator()
    {
        var store = Database.Emulators;
        long game = Rom("Console");
        var entry = Assert.Single(Database.Library.ListPage().Entries);
        Assert.Null(store.Resolve(entry));
        Assert.Equal(LaunchProblem.NeedsEmulator, GameLauncher.Plan(entry, store.Resolve(entry)).Problem);

        long main = store.Save(null, new("Main", Program("Main"), "{rom}", [new("Console", true)]));
        long alternative = store.Save(null, new("Alternative", Program("Alt"), "-b {rom}", [new("Console", false)]));
        Assert.Equal(main, store.Resolve(entry)!.Emulator.Id);

        store.SaveGameSettings(game, alternative, alternative, "--fullscreen {rom}");
        store.SaveGameSettings(game, alternative, main, "--main-only {rom}");
        var resolved = store.Resolve(entry)!;
        Assert.Equal(alternative, resolved.Emulator.Id);
        Assert.Equal("--fullscreen {rom}", resolved.Arguments);
        var plan = GameLauncher.Plan(entry, resolved);
        Assert.True(plan is { Ready: true, UseShell: false, Observable: true });
        Assert.Equal(["--fullscreen", entry.Location], plan.Arguments);
        Assert.Equal(Path.GetDirectoryName(resolved.Emulator.Executable), plan.WorkingDirectory);

        store.SaveGameSettings(game, null, alternative, "");
        Assert.Null(store.GetGameArguments(game, alternative));
        Assert.Equal(("Main", "--main-only {rom}"), (store.Resolve(entry)!.Emulator.Name, store.Resolve(entry)!.Arguments));
        Assert.Throws<InvalidEmulatorException>(() => store.SaveGameSettings(game, null, main, "\"open"));

        store.SaveGameSettings(game, alternative, alternative, null);
        store.Delete(alternative);
        Assert.Null(store.GetGameEmulator(game));
        Assert.Equal(main, store.Resolve(entry)!.Emulator.Id);

        File.Delete(store.Get(main)!.Executable);
        Assert.Equal(LaunchProblem.MissingEmulator, GameLauncher.Plan(entry, store.Resolve(entry)).Problem);
        File.Delete(entry.Location);
        Assert.Equal(LaunchProblem.MissingFile, GameLauncher.Plan(entry, store.Resolve(entry)).Problem);
    }

    [Fact]
    public async Task StartsTheEmulatorWithTheRomPathIntact()
    {
        var store = Database.Emulators;
        Rom("Fixture console");
        var entry = Assert.Single(Database.Library.ListPage().Entries);
        // cmd.exe stands in for an emulator: it exits with 7 only when it receives the exact ROM path.
        store.Save(null, new("Command", Program("Command emu", "cmd.exe"), "/c if exist {rom} (exit 7) else (exit 3)", [new("Fixture console", true)]));
        var result = GameLauncher.Start(GameLauncher.Plan(entry, store.Resolve(entry)));
        Assert.True(result.Started);
        await result.Process!.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(7, result.Process.ExitCode);
    }

    [Fact]
    public void BackupsKeepEmulatorsAndGameChoices()
    {
        var store = Database.Emulators;
        long game = Rom("Console");
        long emulator = store.Save(null, new("Kept", Program("Kept"), "{rom}", [new("Console", true)]));
        store.SaveGameSettings(game, emulator, emulator, "-x {rom}");
        string backup = Path.Combine(_temp.FullName, "emulators" + LauncherBackups.Extension);
        Database.Backups.Export(backup);
        Database.Backups.Reset();
        Assert.Empty(store.List());
        Database.Backups.Restore(backup);
        Assert.Equal(emulator, store.GetGameEmulator(game));
        Assert.Equal("-x {rom}", store.GetGameArguments(game, emulator));
    }

    private long Rom(string platform)
    {
        string folder = Directory.CreateDirectory(Path.Combine(_temp.FullName, "My ROMs")).FullName;
        string rom = Path.Combine(folder, "Space & Time (USA).sfc");
        File.WriteAllText(rom, "rom");
        Database.Library.Import(new GameImport(GameSource.Rom, rom, platform));
        return Assert.Single(Database.Library.ListPage().Entries).Id;
    }

    private string Program(string folder, string source = "whoami.exe")
    {
        string path = Path.Combine(Directory.CreateDirectory(Path.Combine(_temp.FullName, folder)).FullName, "emulator.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, source), path);
        return path;
    }

    public void Dispose()
    {
        try { _temp.Delete(recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
