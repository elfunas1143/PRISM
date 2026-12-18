using System.Globalization;
using System.Text;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>How a model is built and opened. Each template has its own structure, pivots and animations.</summary>
public enum PhysicalTemplate
{
    /// <summary>Case whose front cover turns on a hinge at the spine: jewel cases and keep cases.</summary>
    HingedCase,
    /// <summary>Cardboard box whose top flap lifts to reveal a cartridge.</summary>
    CardboardBox,
    /// <summary>Thin card for digital games: original cover on the front, metadata and a decorative code on the back.</summary>
    CodeCard,
    /// <summary>Virtual case for digital games, distinct from any real format.</summary>
    VirtualCase
}

/// <summary>
/// How the dimensions are known. Design marks the virtual templates (booklet, virtual case), which have no physical
/// counterpart and are never presented as verified.
/// </summary>
public enum DimensionSource { Verified, Approximate, Custom, Design }
public sealed record PhysicalDimensions(float Width, float Height, float Depth);

/// <summary>What a case holds. A UMD is an optical disc inside its own plastic shell.</summary>
public enum PhysicalMedia { None, Disc, Cartridge, Umd }

/// <summary>
/// A physical format with real outer dimensions in millimetres (width across the front, height, depth) and the
/// media it holds. Consoles that share an equivalent format share the model; different formats keep their own.
/// </summary>
public sealed record PhysicalFormat(string Key, string Spanish, string English, PhysicalTemplate Template,
    float Width, float Height, float Depth, PhysicalMedia Media, float MediaWidth, float MediaHeight, float MediaDepth,
    int Capacity, DimensionSource DimensionSource, string SourceSpanish, string SourceEnglish)
{
    public string Name(LauncherLanguage language) => language == LauncherLanguage.Spanish ? Spanish : English;

    /// <summary>Where the dimensions come from, with the note that explains an approximation.</summary>
    public string Source(LauncherLanguage language) => language == LauncherLanguage.Spanish ? SourceSpanish : SourceEnglish;
}

/// <summary>The format shown for a game, how many media it holds and whether the user chose it.</summary>
/// <param name="Region">The game's region from its metadata, which decides regional colours (a PAL PS2 case is blue).</param>
public sealed record PhysicalAssignment(PhysicalFormat Format, int MediaCount, bool Manual, PhysicalFormat Proposed, string Region = "")
{
    /// <summary>The platform whose shelf shows the game when it is not its own (R7): its case takes that console's look.</summary>
    public string? DisplayPlatform { get; init; }
}

/// <summary>How a PC game without a format of its own is shown (user's decision, 2026-12-12).</summary>
/// <summary>How PC games without a format of their own are shown; stored as 0, 1 and 2.</summary>
public enum PcPresentation { Booklet, BigBox, Dvd }

public sealed class PhysicalFormats
{
    public const string CodeCardKey = "code-card";
    public const string VirtualCaseKey = "virtual-case";

    // Sources of the catalogue dimensions. Verified means a published reference gives the outer size of that exact
    // format; Approximate means the size is estimated, derived, contradicted between sources or taken from a
    // replacement case. Measuring a real unit can promote an approximate size to verified.
    private const string KeepCase = "Wikipedia, Keep case (https://en.wikipedia.org/wiki/Keep_case)";
    private const string DiscPackaging = "Wikipedia, Optical disc packaging (https://en.wikipedia.org/wiki/Optical_disc_packaging)";
    private const string Design = "Project Launcher";

    public static readonly IReadOnlyList<PhysicalFormat> All =
    [
        new("cd-jewel", "Caja jewel de CD", "CD jewel case", PhysicalTemplate.HingedCase, 142, 125, 10, PhysicalMedia.Disc, 120, 120, 1.2f, 1,
            DimensionSource.Verified, DiscPackaging + ": 142 × 125 × 10 mm",
            DiscPackaging + ": 142 × 125 × 10 mm"),
        new("cd-jewel-multi", "Caja jewel multidisco", "Multi-disc jewel case", PhysicalTemplate.HingedCase, 142, 125, 24, PhysicalMedia.Disc, 120, 120, 1.2f, 4,
            DimensionSource.Approximate, DiscPackaging + ": «algo más gruesa que dos cajas jewel apiladas», de 2 a 6 discos; grosor estimado",
            DiscPackaging + ": \"slightly thicker than two normal jewel cases\", 2 to 6 discs; estimated depth"),
        new("dvd-case", "Caja de DVD", "DVD keep case", PhysicalTemplate.HingedCase, 135, 190, 14, PhysicalMedia.Disc, 120, 120, 1.2f, 2,
            DimensionSource.Verified, KeepCase + ": 190 × 135 mm fijos; Wii y Wii U 190 × 135 × 14 mm",
            KeepCase + ": fixed 190 × 135 mm; Wii and Wii U 190 × 135 × 14 mm"),
        new("gamecube-case", "Caja de GameCube", "GameCube case", PhysicalTemplate.HingedCase, 135, 190, 14, PhysicalMedia.Disc, 80, 80, 1.2f, 2,
            DimensionSource.Approximate, KeepCase + ": sin medida para América y Europa; se toma la caja de tamaño completo",
            KeepCase + ": no size for America and Europe; the full-size case is used"),
        new("bluray-game", "Caja de Blu-ray de consola", "Console Blu-ray case", PhysicalTemplate.HingedCase, 135, 171.5f, 13, PhysicalMedia.Disc, 120, 120, 1.2f, 2,
            DimensionSource.Approximate, KeepCase + ": Blu-ray de vídeo 171,5 × 135 × 13 mm; sin medida propia de PS4, PS5 ni Xbox",
            KeepCase + ": Blu-ray video 171.5 × 135 × 13 mm; no own size for PS4, PS5 or Xbox"),
        new("ps3-case", "Caja de PS3", "PS3 case", PhysicalTemplate.HingedCase, 133, 167, 14, PhysicalMedia.Disc, 120, 120, 1.2f, 2,
            DimensionSource.Approximate, "Caja de repuesto, https://www.duplication.com/PS3-CL-3.html: 133 × 167 × 14 mm",
            "Replacement case, https://www.duplication.com/PS3-CL-3.html: 133 × 167 × 14 mm"),
        new("ds-case", "Caja de DS", "DS case", PhysicalTemplate.HingedCase, 122, 135, 15, PhysicalMedia.Cartridge, 35, 33, 3.8f, 1,
            DimensionSource.Verified, KeepCase + ": Nintendo DS, América y Japón, 135 × 122 × 15 mm",
            KeepCase + ": Nintendo DS, America and Japan, 135 × 122 × 15 mm"),
        new("3ds-case", "Caja de 3DS", "3DS case", PhysicalTemplate.HingedCase, 122, 135, 12, PhysicalMedia.Cartridge, 35, 33, 3.8f, 1,
            DimensionSource.Verified, KeepCase + ": Nintendo 3DS, todas las regiones, 135 × 122 × 12 mm",
            KeepCase + ": Nintendo 3DS, all regions, 135 × 122 × 12 mm"),
        new("switch-case", "Caja de Switch", "Switch case", PhysicalTemplate.HingedCase, 104, 170, 10, PhysicalMedia.Cartridge, 21, 31, 3.3f, 1,
            DimensionSource.Verified, KeepCase + ": Nintendo Switch, 170 × 104 × 10 mm",
            KeepCase + ": Nintendo Switch, 170 × 104 × 10 mm"),
        new("psp-case", "Caja de PSP", "PSP case", PhysicalTemplate.HingedCase, 99, 168, 14, PhysicalMedia.Umd, 64, 65, 4.2f, 1,
            DimensionSource.Verified, KeepCase + ": PlayStation Portable, 168 × 99 × 14 mm; UMD de unos 64 mm (https://en.wikipedia.org/wiki/Universal_Media_Disc)",
            KeepCase + ": PlayStation Portable, 168 × 99 × 14 mm; UMD about 64 mm (https://en.wikipedia.org/wiki/Universal_Media_Disc)"),
        new("vita-case", "Caja de PS Vita", "PS Vita case", PhysicalTemplate.HingedCase, 105, 135, 12, PhysicalMedia.Cartridge, 22, 30, 1.6f, 1,
            DimensionSource.Verified, KeepCase + ": PlayStation Vita, 135 × 105 × 12 mm; tarjeta estimada",
            KeepCase + ": PlayStation Vita, 135 × 105 × 12 mm; estimated card"),
        new("n64-box", "Caja de cartón de N64", "N64 cardboard box", PhysicalTemplate.CardboardBox, 180, 128, 36, PhysicalMedia.Cartridge, 117, 89, 20, 1,
            DimensionSource.Approximate, "Caja estimada; cartucho 117 × 89 × 20 mm según https://www.ifixit.com/Device/Nintendo_64_Cartridges",
            "Estimated box; 117 × 89 × 20 mm cartridge per https://www.ifixit.com/Device/Nintendo_64_Cartridges"),
        new("pc-bigbox", "Big Box de PC", "PC big box", PhysicalTemplate.CardboardBox, 180, 225, 55, PhysicalMedia.Disc, 120, 120, 1.2f, 4,
            DimensionSource.Approximate, "Estimación; el tamaño varía según el editor: usar medidas personalizadas",
            "Estimate; the size varies by publisher: use custom dimensions"),
        // Retro consoles (user's request, 2026-12-13). Their sizes are estimates from photographs of common releases, not
        // measured units: cardboard boxes also take the proportions of the front cover the game has (see AssignMany).
        new("nes-box", "Caja de cartón de NES", "NES cardboard box", PhysicalTemplate.CardboardBox, 127, 178, 28, PhysicalMedia.Cartridge, 120, 133, 17, 1,
            DimensionSource.Approximate, "Estimación de la caja norteamericana; cartucho de unos 120 × 133 × 17 mm",
            "Estimate of the North American box; cartridge about 120 × 133 × 17 mm"),
        new("snes-box", "Caja de cartón de Super Nintendo", "Super Nintendo cardboard box", PhysicalTemplate.CardboardBox, 182, 128, 38, PhysicalMedia.Cartridge, 120, 86, 20, 1,
            DimensionSource.Approximate, "Estimación de la caja norteamericana, horizontal como la de N64; cartucho de unos 120 × 86 × 20 mm",
            "Estimate of the North American box, landscape like the N64 one; cartridge about 120 × 86 × 20 mm"),
        new("neogeo-box", "Caja de Neo Geo AES", "Neo Geo AES box", PhysicalTemplate.CardboardBox, 230, 300, 50, PhysicalMedia.Cartridge, 210, 145, 31, 1,
            DimensionSource.Approximate, "Estimación de la caja grande de AES; cartucho de unos 210 × 145 × 31 mm",
            "Estimate of the large AES box; cartridge about 210 × 145 × 31 mm"),
        new("sms-case", "Caja de Master System", "Master System case", PhysicalTemplate.HingedCase, 133, 190, 22, PhysicalMedia.Cartridge, 107, 80, 16, 1,
            DimensionSource.Approximate, "Estimación de la caja de plástico occidental; cartucho de unos 107 × 80 × 16 mm",
            "Estimate of the western plastic case; cartridge about 107 × 80 × 16 mm"),
        new("genesis-case", "Caja de Genesis / Mega Drive", "Genesis / Mega Drive case", PhysicalTemplate.HingedCase, 137, 197, 25, PhysicalMedia.Cartridge, 110, 135, 18, 1,
            DimensionSource.Approximate, "Estimación de la caja de plástico norteamericana; cartucho de unos 110 × 135 × 18 mm",
            "Estimate of the North American plastic case; cartridge about 110 × 135 × 18 mm"),
        new("gameboy-box", "Caja de cartón de Game Boy", "Game Boy cardboard box", PhysicalTemplate.CardboardBox, 115, 127, 28, PhysicalMedia.Cartridge, 57, 65, 8, 1,
            DimensionSource.Approximate, "Estimación de la caja de Game Boy y Game Boy Color; cartucho de 57 × 65 × 8 mm",
            "Estimate of the Game Boy and Game Boy Color box; 57 × 65 × 8 mm cartridge"),
        new("gba-box", "Caja de cartón de Game Boy Advance", "Game Boy Advance cardboard box", PhysicalTemplate.CardboardBox, 122, 122, 25, PhysicalMedia.Cartridge, 57, 35, 8, 1,
            DimensionSource.Approximate, "Estimación de la caja de Game Boy Advance; cartucho de 57 × 35 × 8 mm",
            "Estimate of the Game Boy Advance box; 57 × 35 × 8 mm cartridge"),
        new("gamegear-box", "Caja de cartón de Game Gear", "Game Gear cardboard box", PhysicalTemplate.CardboardBox, 115, 150, 25, PhysicalMedia.Cartridge, 68, 55, 9, 1,
            DimensionSource.Approximate, "Estimación de la caja de Game Gear; cartucho de unos 68 × 55 × 9 mm",
            "Estimate of the Game Gear box; cartridge about 68 × 55 × 9 mm"),
        new(CodeCardKey, "Folleto digital", "Digital booklet", PhysicalTemplate.CodeCard, 100, 150, 1.2f, PhysicalMedia.None, 0, 0, 0, 0,
            DimensionSource.Design, Design, Design),
        new(VirtualCaseKey, "Caja virtual", "Virtual case", PhysicalTemplate.VirtualCase, 135, 170, 12, PhysicalMedia.None, 0, 0, 0, 0,
            DimensionSource.Design, Design, Design)
    ];

    // Platform aliases, compared folded and without spaces or punctuation. Equivalence comes from the real format,
    // never from the name alone: PS3 keeps its own case; PS4, PS5 and Xbox One share the console Blu-ray case.
    private static readonly (string Format, string[] Platforms)[] Proposals =
    [
        // Saturn and Dreamcast games came in CD jewel cases (Japan, and Dreamcast in America too): they share it.
        ("cd-jewel", ["playstation", "ps1", "psx", "psone", "playstation1", "sonyplaystation", "segasaturn", "saturn",
            "dreamcast", "segadreamcast", "dc"]),
        ("dvd-case", ["playstation2", "ps2", "xbox", "xbox360", "wii", "wiiu"]),
        ("gamecube-case", ["gamecube", "nintendogamecube", "ngc", "gc"]),
        ("ps3-case", ["playstation3", "ps3"]),
        ("bluray-game", ["playstation4", "ps4", "playstation5", "ps5", "xboxone", "xboxseriesx", "xboxseriess", "xboxseriesxs", "xboxseries"]),
        ("ds-case", ["nintendods", "ds", "nds"]),
        ("3ds-case", ["nintendo3ds", "3ds", "new3ds", "newnintendo3ds"]),
        // Switch 2 cases have the size of the Switch ones (user's decision, 2026-12-13): the colour tells them apart.
        ("switch-case", ["nintendoswitch", "switch", "nintendoswitch2", "switch2", "ns2"]),
        ("n64-box", ["nintendo64", "n64"]),
        ("psp-case", ["playstationportable", "psp", "sonypsp"]),
        ("vita-case", ["playstationvita", "psvita", "vita", "sonyplaystationvita"]),
        ("nes-box", ["nes", "nintendoentertainmentsystem", "nintendones", "famicom", "familycomputer"]),
        ("snes-box", ["supernintendo", "snes", "superfamicom", "supernes", "supernintendoentertainmentsystem", "nintendosupernintendo"]),
        ("neogeo-box", ["neogeo", "neogeoaes", "snkneogeo", "neogeomvs", "aes"]),
        ("sms-case", ["segamastersystem", "mastersystem", "sms", "markiii", "segamarkiii"]),
        ("genesis-case", ["segagenesis", "genesis", "megadrive", "segamegadrive", "md"]),
        ("gameboy-box", ["gameboy", "nintendogameboy", "gb", "gameboycolor", "nintendogameboycolor", "gbc"]),
        ("gba-box", ["gameboyadvance", "nintendogameboyadvance", "gba"]),
        ("gamegear-box", ["segagamegear", "gamegear", "gg"])
    ];

    private readonly LauncherDatabase _database;

    internal PhysicalFormats(LauncherDatabase database) => _database = database;

    /// <summary>
    /// The default presentation of PC games, chosen in Settings › Artwork. A game's own format (the «3D box» switch of
    /// the resource manager or the format tab) always wins.
    /// </summary>
    public PcPresentation PcDefault
    {
        get
        {
            using var connection = _database.Open();
            return ReadPcDefault(connection);
        }
        set
        {
            using var connection = _database.Open();
            using var command = new SqliteCommand("""
                INSERT INTO physical_preferences(id, pc_format) VALUES(1, $format)
                ON CONFLICT(id) DO UPDATE SET pc_format=excluded.pc_format;
                """, connection);
            command.Parameters.AddWithValue("$format", (int)value);
            command.ExecuteNonQuery();
        }
    }

    private static PcPresentation ReadPcDefault(SqliteConnection connection)
    {
        using var command = new SqliteCommand("SELECT pc_format FROM physical_preferences WHERE id=1;", connection);
        // Without a stored choice, the DVD case (instrucción del usuario, 2026-12-18).
        return command.ExecuteScalar() is long value && value is >= 0 and <= 2 ? (PcPresentation)value : PcPresentation.Dvd;
    }

    /// <summary>A PC game: a PC platform, or an executable or a PC store game (Steam, Epic).</summary>
    /// <summary>The format of a PC presentation: the DVD case, the PC big box or the digital booklet.</summary>
    public static string PcFormatKey(PcPresentation presentation) => presentation switch
    {
        PcPresentation.BigBox => "pc-bigbox",
        PcPresentation.Booklet => CodeCardKey,
        _ => "dvd-case"
    };

    public static bool IsPc(GameEntry game) =>
        Key(game.Platform) is "pc" or "windows" or "dos" or "msdos" or "ibmpc"
        || game.Source is GameSource.Windows or GameSource.Steam or GameSource.Epic;

    public static PhysicalFormat? Find(string key) => All.FirstOrDefault(format => format.Key == key);

    /// <summary>
    /// The format that replaces a retired one, for choices stored before it was retired (a restored backup, an old
    /// database). R4.2 retired the PAL PlayStation jewel case: the NTSC jewel case serves every region, and the
    /// multi-disc one when the game has more than one disc. Other keys are returned unchanged.
    /// </summary>
    public static string Current(string key, int discs) => key switch
    {
        RetiredPalJewel or RetiredLongBox => discs > 1 ? "cd-jewel-multi" : "cd-jewel",
        RetiredEuropeanDs => "ds-case",
        RetiredJapaneseGameCube => "gamecube-case",
        RetiredSwitchSteelBook => "switch-case",
        _ => key
    };

    /// <summary>The European DS case, retired in R4.2: only 5 mm thicker and clear, it shares the DS case (NTSC first).</summary>
    public const string RetiredEuropeanDs = "ds-eu";

    /// <summary>
    /// Retired at the user's request (2026-12-13): the Japanese GameCube case, the Switch SteelBook and the disc SteelBook.
    /// The first two return to their console's case; a disc SteelBook, whose console the key does not name, is no
    /// longer a format and the game returns to its automatic proposal.
    /// </summary>
    public const string RetiredJapaneseGameCube = "gamecube-jp";
    public const string RetiredSwitchSteelBook = "switch-steelbook";
    public const string RetiredDiscSteelBook = "steelbook";

    /// <summary>The PlayStation long box, retired at the user's request (2026-12-12): its games take the jewel case.</summary>
    public const string RetiredLongBox = "ps1-longbox";

    /// <summary>The PAL PlayStation jewel case, retired in R4.2 in favour of the shared jewel case.</summary>
    public const string RetiredPalJewel = "ps1-pal";

    /// <summary>
    /// The automatic proposal: PC games get the edition their metadata names (big box, DVD, jewel case) or else the
    /// default chosen in Settings (DVD case, PC big box or digital booklet); other digital games get the digital booklet; ROMs get
    /// the format of their console, a multi-disc case when the metadata lists more discs than the single case holds,
    /// or the virtual case when the console is unknown.
    /// </summary>
    public static PhysicalFormat Propose(GameEntry game, GameDetails details, PcPresentation pcDefault = PcPresentation.Dvd)
    {
        string platform = Key(game.Platform);
        string edition = Key(game.Edition + " " + details.DistributionFormat);
        if (IsPc(game))
        {
            if (edition.Contains("bigbox")) return Find("pc-bigbox")!;
            if (edition.Contains("dvd")) return Find("dvd-case")!;
            if (edition.Contains("jewel")) return Find("cd-jewel")!;
            return Find(PcFormatKey(pcDefault))!;
        }
        if (game.Source != GameSource.Rom) return Find(CodeCardKey)!;
        var key = Proposals.FirstOrDefault(entry => entry.Platforms.Contains(platform)).Format ?? VirtualCaseKey;
        // R4.2: one jewel model for every region; the region stays in the metadata, only the model is shared.
        if (key == "cd-jewel" && DiscCount(details) > 1) key = "cd-jewel-multi";
        return Find(key)!;
    }

    /// <summary>Discs from the metadata: the first whole number between 1 and 9, or 1 when it is missing.</summary>
    public static int DiscCount(GameDetails details)
    {
        foreach (string part in details.DiscCount.Split([' ', ',', ';', '/', '(', ')'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out int count) && count is >= 1 and <= 9)
                return count;
        }
        return 1;
    }

    public PhysicalAssignment Assign(GameEntry game) => AssignMany([game])[game.Id];

    /// <summary>
    /// The assignment of many games with a fixed number of queries, for views that place a whole shelf at once.
    /// </summary>
    public IReadOnlyDictionary<long, PhysicalAssignment> AssignMany(IReadOnlyCollection<GameEntry> games)
    {
        var wanted = games.Select(game => game.Id).ToHashSet();
        var chosen = new Dictionary<long, (string? Format, PhysicalDimensions? Dimensions)>();
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("""
            SELECT g.id, f.format, d.width, d.height, d.depth FROM games g
            LEFT JOIN game_physical_formats f ON f.game_id=g.id
            LEFT JOIN game_physical_dimensions d ON d.game_id=g.id
            WHERE f.game_id IS NOT NULL OR d.game_id IS NOT NULL;
            """, connection))
        using (var reader = command.ExecuteReader())
        {
            while (reader.Read())
            {
                long id = reader.GetInt64(0);
                if (wanted.Contains(id))
                    chosen[id] = (reader.IsDBNull(1) ? null : reader.GetString(1),
                        reader.IsDBNull(2) ? null : new PhysicalDimensions(reader.GetFloat(2), reader.GetFloat(3), reader.GetFloat(4)));
            }
        }
        var details = games.Count == 1 ? new Dictionary<long, GameDetails> { [games.First().Id] = _database.Metadata.GetDetails(games.First().Id) }
            : _database.Collections.ReadDetails();
        var result = new Dictionary<long, PhysicalAssignment>();
        var display = _database.Shelves.DisplayPlatforms();
        PcPresentation pcDefault;
        using (var connection = _database.Open())
            pcDefault = ReadPcDefault(connection);
        foreach (var game in games)
        {
            var info = details.GetValueOrDefault(game.Id) ?? new GameDetails();
            // R7: a game on another platform's shelf takes that platform's format, as a disc of that console would.
            var proposed = display.TryGetValue(game.Id, out var shown) ? Propose(game with { Platform = shown, Source = GameSource.Rom }, info, pcDefault)
                : Propose(game, info, pcDefault);
            var (key, dimensions) = chosen.GetValueOrDefault(game.Id);
            var manual = key is null ? null : Find(Current(key, DiscCount(info)));
            var format = manual ?? proposed;
            if (dimensions is null && Adapts(format) && _database.Resources.ImageSize(game.Id, ResourceKind.FrontCover) is { Width: > 0, Height: > 0 } cover)
                format = FitToCover(format, cover.Width / (float)cover.Height);
            if (dimensions is not null)
                format = format with { Width = dimensions.Width, Height = dimensions.Height, Depth = dimensions.Depth,
                    DimensionSource = DimensionSource.Custom, SourceSpanish = "Usuario", SourceEnglish = "User" };
            int media = format.Media == PhysicalMedia.None ? 0 : Math.Clamp(DiscCount(info), 1, format.Capacity);
            result[game.Id] = new PhysicalAssignment(format, media, manual is not null, proposed, info.Region)
            {
                DisplayPlatform = display.GetValueOrDefault(game.Id)
            };
        }
        return result;
    }

    /// <summary>
    /// Formats whose real size varies, so they take the proportions of the game's front cover instead of cropping it
    /// (user's request, 2026-12-13): the PC big box (its size depends on the publisher), the digital booklet and the
    /// cardboard boxes of the consoles, whose sizes are estimates. Moulded cases keep their real size.
    /// </summary>
    public static bool Adapts(PhysicalFormat format) =>
        (format.Template is PhysicalTemplate.CardboardBox or PhysicalTemplate.CodeCard || format.Key == DvdCaseKey) && format.DimensionSource != DimensionSource.Custom;

    /// <summary>The DVD keep case, which narrows to a SteamGridDB 600 × 900 cover (2:3) instead of cropping it.</summary>
    public const string DvdCaseKey = "dvd-case";

    /// <summary>
    /// The format with the width that gives the front the cover's proportions (width over height), keeping its height.
    /// A console box stays within a quarter of its own proportions and never gets narrower than what it holds; the
    /// PC formats follow any portrait cover up to a square booklet or a wide big box.
    /// </summary>
    public static PhysicalFormat FitToCover(PhysicalFormat format, float aspect)
    {
        float nominal = format.Width / format.Height;
        bool pc = format.Key is "pc-bigbox" or CodeCardKey;
        // A DVD case only narrows, down to a 2:3 cover (instrucción del usuario, 2026-12-18): a wider cover is a real
        // DVD print and keeps the real case; a narrower one is cropped at 2:3 as before.
        float wanted = pc ? Math.Clamp(aspect, 0.5f, format.Key == CodeCardKey ? 1f : 1.5f)
            : format.Key == DvdCaseKey ? Math.Clamp(aspect, 2f / 3, nominal)
            : Math.Clamp(aspect, nominal * 0.8f, nominal * 1.25f);
        float width = format.Height * wanted;
        if (format.Media != PhysicalMedia.None)
            width = Math.Max(width, format.MediaWidth + 6);
        return Math.Abs(width / format.Width - 1) <= 0.02f ? format : format with { Width = MathF.Round(width, 1) };
    }

    /// <summary>Stores the user's format for a game, or returns it to the automatic proposal with null.</summary>
    public void Choose(long gameId, string? key, PhysicalDimensions? dimensions = null)
    {
        if (key is not null && Find(key) is null)
            throw new ArgumentException("Unknown physical format.", nameof(key));
        if (dimensions is not null && !(dimensions.Width is >= 1 and <= 600 && dimensions.Height is >= 1 and <= 600
            && dimensions.Depth is >= 0.5f and <= 600))
            throw new ArgumentOutOfRangeException(nameof(dimensions));
        using var connection = _database.Open();
        using var transaction = connection.BeginTransaction();
        using var command = new SqliteCommand(key is null
            ? "DELETE FROM game_physical_formats WHERE game_id=$game;"
            : "INSERT INTO game_physical_formats(game_id, format) VALUES($game, $format) ON CONFLICT(game_id) DO UPDATE SET format=excluded.format;",
            connection, transaction);
        command.Parameters.AddWithValue("$game", gameId);
        if (key is not null)
            command.Parameters.AddWithValue("$format", key);
        command.ExecuteNonQuery();
        command.CommandText = "DELETE FROM game_physical_dimensions WHERE game_id=$game;";
        command.ExecuteNonQuery();
        if (dimensions is not null)
        {
            command.CommandText = "INSERT INTO game_physical_dimensions VALUES($game,$width,$height,$depth);";
            command.Parameters.AddWithValue("$width", dimensions.Width);
            command.Parameters.AddWithValue("$height", dimensions.Height);
            command.Parameters.AddWithValue("$depth", dimensions.Depth);
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>
    /// A decorative code for the digital booklet. It is derived from the game so it stays the same, uses a letter
    /// set that cannot form a real store key format, and is always shown as not redeemable.
    /// </summary>
    public static string DecorativeCode(long gameId)
    {
        const string symbols = "ACEFHJKMNPRTWXY3479";
        ulong value = (ulong)gameId * 0x9E3779B97F4A7C15UL ^ 0xD1B54A32D192ED03UL;
        var code = new StringBuilder("PL-");
        for (int index = 0; index < 12; index++)
        {
            if (index is 4 or 8)
                code.Append('-');
            value = value * 6364136223846793005UL + 1442695040888963407UL;
            code.Append(symbols[(int)(value >> 33) % symbols.Length]);
        }
        return code.ToString();
    }

    /// <summary>A platform or region name folded for comparison: lower case, without accents, spaces or punctuation.</summary>
    public static string Fold(string text) => Key(text);

    private static string Key(string platform)
    {
        var folded = new StringBuilder();
        foreach (char character in platform.Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(character))
                folded.Append(char.ToLowerInvariant(character));
        }
        return folded.ToString();
    }
}
