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

public enum DimensionSource { Verified, Approximate, Custom }
public sealed record PhysicalDimensions(float Width, float Height, float Depth);

public enum PhysicalMedia { None, Disc, Cartridge }

/// <summary>
/// A physical format with real outer dimensions in millimetres (width across the front, height, depth) and the
/// media it holds. Consoles that share an equivalent format share the model; different formats keep their own.
/// </summary>
public sealed record PhysicalFormat(string Key, string Spanish, string English, PhysicalTemplate Template,
    float Width, float Height, float Depth, PhysicalMedia Media, float MediaWidth, float MediaHeight, float MediaDepth,
    int Capacity, DimensionSource DimensionSource, string Source)
{
    public string Name(LauncherLanguage language) => language == LauncherLanguage.Spanish ? Spanish : English;
}

/// <summary>The format shown for a game, how many media it holds and whether the user chose it.</summary>
public sealed record PhysicalAssignment(PhysicalFormat Format, int MediaCount, bool Manual, PhysicalFormat Proposed);

public sealed class PhysicalFormats
{
    public const string CodeCardKey = "code-card";
    public const string VirtualCaseKey = "virtual-case";

    private const string InitialCatalog = "Project Launcher · F5-02";
    private const string KeepCase = "https://en.wikipedia.org/wiki/Keep_case";
    private const string SteelBook = "https://steelbook.com/faq/";

    public static readonly IReadOnlyList<PhysicalFormat> All =
    [
        new("cd-jewel", "Caja jewel de CD", "CD jewel case", PhysicalTemplate.HingedCase, 142, 125, 10.4f, PhysicalMedia.Disc, 120, 120, 1.2f, 1, DimensionSource.Verified, InitialCatalog),
        new("cd-jewel-multi", "Caja jewel multidisco", "Multi-disc jewel case", PhysicalTemplate.HingedCase, 142, 125, 24, PhysicalMedia.Disc, 120, 120, 1.2f, 4, DimensionSource.Verified, InitialCatalog),
        new("dvd-case", "Caja de DVD", "DVD keep case", PhysicalTemplate.HingedCase, 135, 190, 14, PhysicalMedia.Disc, 120, 120, 1.2f, 2, DimensionSource.Verified, InitialCatalog),
        new("gamecube-case", "Caja de GameCube", "GameCube case", PhysicalTemplate.HingedCase, 135, 190, 14, PhysicalMedia.Disc, 80, 80, 1.2f, 2, DimensionSource.Approximate, InitialCatalog),
        new("bluray-game", "Caja de Blu-ray de consola", "Console Blu-ray case", PhysicalTemplate.HingedCase, 135, 171.5f, 13, PhysicalMedia.Disc, 120, 120, 1.2f, 2, DimensionSource.Approximate, KeepCase),
        new("ds-case", "Caja de DS", "DS case", PhysicalTemplate.HingedCase, 135, 122, 14, PhysicalMedia.Cartridge, 35, 33, 3.8f, 1, DimensionSource.Approximate, KeepCase),
        new("switch-case", "Caja de Switch", "Switch case", PhysicalTemplate.HingedCase, 105, 170, 11, PhysicalMedia.Cartridge, 31, 21, 3.3f, 1, DimensionSource.Verified, InitialCatalog),
        new("n64-box", "Caja de cartón de N64", "N64 cardboard box", PhysicalTemplate.CardboardBox, 180, 128, 36, PhysicalMedia.Cartridge, 117, 89, 20, 1, DimensionSource.Approximate, InitialCatalog),
        new("ps1-longbox", "Caja larga de PlayStation", "PlayStation long box", PhysicalTemplate.HingedCase, 145, 205, 26, PhysicalMedia.Disc, 120, 120, 1.2f, 1, DimensionSource.Approximate, "https://www.cgagrading.com/playstation-ps1-video-game-long-box-sega-saturn-cd-acrylic-display-case/"),
        new("ps1-pal", "Caja jewel PAL de PlayStation", "PlayStation PAL jewel case", PhysicalTemplate.HingedCase, 142, 129, 17, PhysicalMedia.Disc, 120, 120, 1.2f, 2, DimensionSource.Verified, "https://www.psxpaldb.com/case-types/full-jewel-pal/"),
        new("ps3-case", "Caja de PS3", "PS3 case", PhysicalTemplate.HingedCase, 133, 167, 14, PhysicalMedia.Disc, 120, 120, 1.2f, 2, DimensionSource.Approximate, "https://www.duplication.ca/PS3-CL-3.html"),
        new("pc-bigbox", "Big Box de PC", "PC big box", PhysicalTemplate.CardboardBox, 180, 225, 55, PhysicalMedia.Disc, 120, 120, 1.2f, 4, DimensionSource.Approximate, "https://generalstaff.org/Games/Retro/PCGameBoxes.htm"),
        new("steelbook", "SteelBook de disco", "Disc SteelBook", PhysicalTemplate.HingedCase, 136, 171, 15, PhysicalMedia.Disc, 120, 120, 1.2f, 2, DimensionSource.Approximate, SteelBook),
        new("switch-steelbook", "SteelBook de Switch", "Switch SteelBook", PhysicalTemplate.HingedCase, 105, 170, 12, PhysicalMedia.Cartridge, 31, 21, 3.3f, 1, DimensionSource.Approximate, "https://steelbook.com/releases/steelbook-switch/"),
        new("ds-eu", "Caja europea de DS", "European DS case", PhysicalTemplate.HingedCase, 135, 122, 20, PhysicalMedia.Cartridge, 35, 33, 3.8f, 1, DimensionSource.Approximate, KeepCase),
        new("gamecube-jp", "Caja japonesa de GameCube", "Japanese GameCube case", PhysicalTemplate.HingedCase, 107, 149, 17, PhysicalMedia.Disc, 80, 80, 1.2f, 1, DimensionSource.Approximate, KeepCase),
        new(CodeCardKey, "Folleto digital", "Digital booklet", PhysicalTemplate.CodeCard, 100, 150, 1.2f, PhysicalMedia.None, 0, 0, 0, 0, DimensionSource.Verified, InitialCatalog),
        new(VirtualCaseKey, "Caja virtual", "Virtual case", PhysicalTemplate.VirtualCase, 135, 170, 12, PhysicalMedia.None, 0, 0, 0, 0, DimensionSource.Verified, InitialCatalog)
    ];

    // Platform aliases, compared folded and without spaces or punctuation. Equivalence comes from the real format,
    // never from the name alone: PS3, PS4 and PS5 share a case only after the dimensions are checked (Verified).
    private static readonly (string Format, string[] Platforms)[] Proposals =
    [
        ("cd-jewel", ["playstation", "ps1", "psx", "psone", "playstation1", "sonyplaystation"]),
        ("dvd-case", ["playstation2", "ps2", "xbox", "xbox360", "wii", "wiiu"]),
        ("gamecube-case", ["gamecube", "nintendogamecube", "ngc", "gc"]),
        ("ps3-case", ["playstation3", "ps3"]),
        ("bluray-game", ["playstation4", "ps4", "playstation5", "ps5", "xboxone", "xboxseriesx", "xboxseries"]),
        ("ds-case", ["nintendods", "ds", "nds", "nintendo3ds", "3ds"]),
        ("switch-case", ["nintendoswitch", "switch"]),
        ("n64-box", ["nintendo64", "n64"])
    ];

    private readonly LauncherDatabase _database;

    internal PhysicalFormats(LauncherDatabase database) => _database = database;

    public static PhysicalFormat? Find(string key) => All.FirstOrDefault(format => format.Key == key);

    /// <summary>
    /// The automatic proposal: digital store and executable games get the digital booklet; ROMs get the format of
    /// their console, a multi-disc case when the metadata lists more discs than the single case holds, or the virtual
    /// case when the console is unknown.
    /// </summary>
    public static PhysicalFormat Propose(GameEntry game, GameDetails details)
    {
        string platform = Key(game.Platform);
        string edition = Key(game.Edition + " " + details.DistributionFormat);
        bool pc = platform is "pc" or "windows" or "dos" or "msdos" or "ibmpc";
        if (pc && game.Source is GameSource.Windows or GameSource.Rom)
        {
            if (edition.Contains("bigbox")) return Find("pc-bigbox")!;
            if (edition.Contains("dvd")) return Find("dvd-case")!;
            if (edition.Contains("jewel")) return Find("cd-jewel")!;
        }
        if (game.Source != GameSource.Rom) return Find(CodeCardKey)!;
        string region = Key(details.Region);
        bool european = region is "europe" or "europa" or "eu" or "pal";
        var key = Proposals.FirstOrDefault(entry => entry.Platforms.Contains(platform)).Format ?? VirtualCaseKey;
        if (edition.Contains("steelbook") && key == "switch-case") key = "switch-steelbook";
        else if (edition.Contains("steelbook") && Find(key)?.Media == PhysicalMedia.Disc) key = "steelbook";
        else if (key == "cd-jewel")
        {
            if (DiscCount(details) > 2 || (!european && DiscCount(details) > 1)) key = "cd-jewel-multi";
            else if (edition.Contains("longbox")) key = "ps1-longbox";
            else if (european) key = "ps1-pal";
        }
        else if (key == "gamecube-case" && region is "japan" or "japon" or "jp" or "ntscj") key = "gamecube-jp";
        else if (key == "ds-case" && european && platform is "nintendods" or "ds" or "nds") key = "ds-eu";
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

    public PhysicalAssignment Assign(GameEntry game)
    {
        var details = _database.Metadata.GetDetails(game.Id);
        var proposed = Propose(game, details);
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            SELECT f.format,d.width,d.height,d.depth FROM games g
            LEFT JOIN game_physical_formats f ON f.game_id=g.id
            LEFT JOIN game_physical_dimensions d ON d.game_id=g.id WHERE g.id=$game;
            """, connection);
        command.Parameters.AddWithValue("$game", game.Id);
        using var reader = command.ExecuteReader();
        bool found = reader.Read();
        var manual = found && !reader.IsDBNull(0) ? Find(reader.GetString(0)) : null;
        var format = manual ?? proposed;
        if (found && !reader.IsDBNull(1))
            format = format with { Width = reader.GetFloat(1), Height = reader.GetFloat(2), Depth = reader.GetFloat(3),
                DimensionSource = DimensionSource.Custom, Source = "user" };
        int media = format.Media == PhysicalMedia.None ? 0 : Math.Clamp(DiscCount(details), 1, format.Capacity);
        return new PhysicalAssignment(format, media, manual is not null, proposed);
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
