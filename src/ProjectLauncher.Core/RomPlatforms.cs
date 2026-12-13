namespace ProjectLauncher.Core;

/// <summary>
/// A console with its own 3D case that can be emulated from a file: the files that hold its games, by extension or by
/// exact name (PS3 and PS4 games are a folder whose program is EBOOT.BIN).
/// </summary>
/// <param name="ContainerFolders">Folders inside a game folder that are skipped when the title comes from the folder name.</param>
public sealed record RomPlatform(string Name, IReadOnlyList<string> Extensions, IReadOnlyList<string> FileNames,
    IReadOnlyList<string> ContainerFolders)
{
    /// <summary>Files with the platform's extension that are not games, by name without extension (the Neo Geo BIOS).</summary>
    public IReadOnlyList<string> Ignored { get; init; } = [];

    /// <summary>Whether this path is one of the platform's games.</summary>
    public bool Matches(string path)
    {
        string file = Path.GetFileName(path);
        if (Ignored.Any(name => name.Equals(Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase)))
            return false;
        if (FileNames.Any(name => name.Equals(file, StringComparison.OrdinalIgnoreCase)))
            return true;
        string extension = Path.GetExtension(file).TrimStart('.');
        return extension.Length > 0 && Extensions.Any(item => item.Equals(extension, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// The title for a game found by its exact file name (EBOOT.BIN says nothing): the name of the game folder, past
    /// the folders the format always has. Null for ordinary files, whose own name is the title.
    /// </summary>
    public string? TitleFor(string path)
    {
        string file = Path.GetFileName(path);
        if (!FileNames.Any(name => name.Equals(file, StringComparison.OrdinalIgnoreCase)))
            return null;
        var folder = new DirectoryInfo(Path.GetDirectoryName(path) ?? "");
        while (folder.Parent is not null && ContainerFolders.Any(name => name.Equals(folder.Name, StringComparison.OrdinalIgnoreCase)))
            folder = folder.Parent;
        return folder.Name.Length > 0 ? folder.Name : null;
    }

    /// <summary>The extensions the file browser offers, with their dot.</summary>
    public IReadOnlyList<string> BrowserExtensions => Extensions.Concat(FileNames.Select(Path.GetExtension).OfType<string>())
        .Select(item => "." + item.TrimStart('.').ToLowerInvariant()).Distinct().ToArray();

    /// <summary>What is searched for, for the import screen: «.cue, .chd» or «EBOOT.BIN».</summary>
    public string Describe() => string.Join(", ", Extensions.Select(item => "." + item).Concat(FileNames));
}

/// <summary>A ready-made emulator: its name, the arguments it needs and the consoles it plays.</summary>
/// <param name="Executable">The usual program name, shown as a hint.</param>
public sealed record EmulatorPreset(string Key, string Name, string Executable, string Arguments, IReadOnlyList<string> Platforms);

/// <summary>
/// The consoles with a 3D case that a ROM import offers, and the main emulator profiles for them. PS5, Xbox One,
/// Xbox Series and PS Vita have a case but no emulator that opens a game file, so they are left to «Other platform».
/// Switch 2 shares the Switch file formats; its only emulator, Eden-NX2, is experimental.
/// </summary>
public static class RomPlatforms
{
    private static RomPlatform Files(string name, params string[] extensions) => new(name, extensions, [], []);

    public static readonly IReadOnlyList<RomPlatform> All =
    [
        Files("PlayStation", "cue", "chd", "pbp", "ecm"),
        Files("PlayStation 2", "iso", "chd", "cso", "zso", "cue"),
        new("PlayStation 3", [], ["EBOOT.BIN"], ["USRDIR", "PS3_GAME"]),
        new("PlayStation 4", [], ["eboot.bin"], []),
        Files("PSP", "iso", "cso", "chd", "pbp"),
        Files("Nintendo 64", "z64", "n64", "v64"),
        Files("GameCube", "iso", "gcm", "gcz", "rvz", "ciso"),
        Files("Wii", "iso", "wbfs", "rvz", "gcz", "wia"),
        Files("Wii U", "wua", "wud", "wux"),
        Files("Nintendo Switch", "nsp", "xci"),
        Files("Nintendo Switch 2", "nsp", "xci"),
        Files("Nintendo DS", "nds"),
        Files("Nintendo 3DS", "3ds", "cci", "cxi", "3dsx"),
        Files("Xbox", "iso"),
        Files("Xbox 360", "iso", "zar"),
        Files("NES", "nes", "fds", "unf"),
        Files("Super Nintendo", "sfc", "smc"),
        Files("Neo Geo", "zip", "7z") with { Ignored = ["neogeo"] },
        Files("Sega Master System", "sms"),
        Files("Sega Genesis", "md", "gen", "smd", "bin"),
        Files("Sega Saturn", "cue", "chd", "ccd"),
        Files("Dreamcast", "gdi", "cdi", "chd"),
        Files("Game Boy", "gb"),
        Files("Game Boy Color", "gbc"),
        Files("Game Boy Advance", "gba"),
        Files("Sega Game Gear", "gg")
    ];

    // The arguments follow each emulator's own command line: full screen where it has the option, and the game path
    // last or after its flag. {rom} is the game's full path.
    public static readonly IReadOnlyList<EmulatorPreset> Presets =
    [
        new("duckstation", "DuckStation", "duckstation-qt-x64-ReleaseLTCG.exe", "-batch -fullscreen -- \"{rom}\"", ["PlayStation"]),
        new("pcsx2", "PCSX2", "pcsx2-qt.exe", "-nogui -fullscreen -- \"{rom}\"", ["PlayStation 2"]),
        new("rpcs3", "RPCS3", "rpcs3.exe", "--no-gui --fullscreen \"{rom}\"", ["PlayStation 3"]),
        new("shadps4", "shadPS4", "shadPS4.exe", "\"{rom}\"", ["PlayStation 4"]),
        new("ppsspp", "PPSSPP", "PPSSPPWindows64.exe", "--fullscreen \"{rom}\"", ["PSP"]),
        new("project64", "Project64", "Project64.exe", "\"{rom}\"", ["Nintendo 64"]),
        new("dolphin", "Dolphin", "Dolphin.exe", "-b -e \"{rom}\"", ["GameCube", "Wii"]),
        new("cemu", "Cemu", "Cemu.exe", "-f -g \"{rom}\"", ["Wii U"]),
        new("ryujinx", "Ryujinx", "Ryujinx.exe", "--fullscreen \"{rom}\"", ["Nintendo Switch"]),
        new("eden", "Eden", "eden.exe", "-f -g \"{rom}\"", ["Nintendo Switch"]),
        new("melonds", "melonDS", "melonDS.exe", "-f \"{rom}\"", ["Nintendo DS"]),
        new("azahar", "Azahar", "azahar.exe", "\"{rom}\"", ["Nintendo 3DS"]),
        new("xemu", "xemu", "xemu.exe", "-full-screen -dvd_path \"{rom}\"", ["Xbox"]),
        new("xenia", "Xenia Canary", "xenia_canary.exe", "--fullscreen=true \"{rom}\"", ["Xbox 360"]),
        // Switch 2: Eden-NX2 (2026-10), an experimental build of Eden with Eden's command line.
        new("eden-nx2", "Eden-NX2", "eden.exe", "-f -g \"{rom}\"", ["Nintendo Switch 2"]),
        // Retro consoles: the main standalone emulators, and RetroArch with the usual core for each console. RetroArch
        // looks for the core in its own folder, which is the working folder of every emulator launch.
        new("mesen", "Mesen", "Mesen.exe", "--fullscreen \"{rom}\"",
            ["NES", "Super Nintendo", "Sega Master System", "Sega Game Gear", "Game Boy", "Game Boy Color", "Game Boy Advance"]),
        new("snes9x", "Snes9x", "snes9x-x64.exe", "\"{rom}\"", ["Super Nintendo"]),
        new("mgba", "mGBA", "mGBA.exe", "-f \"{rom}\"", ["Game Boy", "Game Boy Color", "Game Boy Advance"]),
        new("blastem", "BlastEm", "blastem.exe", "-f \"{rom}\"", ["Sega Genesis"]),
        new("mednafen", "Mednafen", "mednafen.exe", "-video.fs 1 \"{rom}\"", ["Sega Saturn"]),
        new("flycast", "Flycast", "flycast.exe", "\"{rom}\"", ["Dreamcast"]),
        new("mame", "MAME", "mame.exe", "-rompath \"{romdir};roms\" {romname}", ["Neo Geo"]),
        RetroArch("nestopia", "Nestopia", ["NES"]),
        RetroArch("snes9x", "Snes9x", ["Super Nintendo"]),
        RetroArch("fbneo", "FinalBurn Neo", ["Neo Geo"]),
        RetroArch("genesis_plus_gx", "Genesis Plus GX", ["Sega Genesis", "Sega Master System", "Sega Game Gear"]),
        RetroArch("mednafen_saturn", "Beetle Saturn", ["Sega Saturn"]),
        RetroArch("flycast", "Flycast", ["Dreamcast"]),
        RetroArch("gambatte", "Gambatte", ["Game Boy", "Game Boy Color"]),
        RetroArch("mgba", "mGBA", ["Game Boy Advance"])
    ];

    private static EmulatorPreset RetroArch(string core, string name, IReadOnlyList<string> platforms) =>
        new("retroarch-" + core.Replace('_', '-'), $"RetroArch ({name})", "retroarch.exe", $"-f -L \"cores\\{core}_libretro.dll\" \"{{rom}}\"", platforms);

    /// <summary>The platform with this name, compared like the library compares platforms.</summary>
    public static RomPlatform? Find(string name)
    {
        string key = LibraryStore.Fold(name.Trim());
        return All.FirstOrDefault(platform => LibraryStore.Fold(platform.Name) == key);
    }
}
