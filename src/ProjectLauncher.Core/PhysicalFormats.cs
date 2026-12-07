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

public enum PhysicalMedia { None, Disc, Cartridge }

/// <summary>
/// A physical format with real outer dimensions in millimetres (width across the front, height, depth) and the
/// media it holds. Consoles that share an equivalent format share the model; different formats keep their own.
/// <paramref name="Verified"/> is false while the dimensions are approximate and must still be checked against a
/// real unit.
/// </summary>
public sealed record PhysicalFormat(string Key, string Spanish, string English, PhysicalTemplate Template,
    float Width, float Height, float Depth, PhysicalMedia Media, float MediaWidth, float MediaHeight, float MediaDepth,
    int Capacity, bool Verified)
{
    public string Name(LauncherLanguage language) => language == LauncherLanguage.Spanish ? Spanish : English;
}

/// <summary>The format shown for a game, how many media it holds and whether the user chose it.</summary>
public sealed record PhysicalAssignment(PhysicalFormat Format, int MediaCount, bool Manual, PhysicalFormat Proposed);

public sealed class PhysicalFormats
{
    public const string CodeCardKey = "code-card";
    public const string VirtualCaseKey = "virtual-case";

    public static readonly IReadOnlyList<PhysicalFormat> All =
    [
        new("cd-jewel", "Caja jewel de CD", "CD jewel case", PhysicalTemplate.HingedCase, 142, 125, 10.4f, PhysicalMedia.Disc, 120, 120, 1.2f, 1, true),
        new("cd-jewel-multi", "Caja jewel multidisco", "Multi-disc jewel case", PhysicalTemplate.HingedCase, 142, 125, 24, PhysicalMedia.Disc, 120, 120, 1.2f, 4, true),
        new("dvd-case", "Caja de DVD", "DVD keep case", PhysicalTemplate.HingedCase, 135, 190, 14, PhysicalMedia.Disc, 120, 120, 1.2f, 2, true),
        new("gamecube-case", "Caja de GameCube", "GameCube case", PhysicalTemplate.HingedCase, 135, 190, 14, PhysicalMedia.Disc, 80, 80, 1.2f, 2, false),
        new("bluray-game", "Caja de Blu-ray de consola", "Console Blu-ray case", PhysicalTemplate.HingedCase, 135, 170, 11, PhysicalMedia.Disc, 120, 120, 1.2f, 2, false),
        new("ds-case", "Caja de DS", "DS case", PhysicalTemplate.HingedCase, 125, 137, 14, PhysicalMedia.Cartridge, 35, 33, 3.8f, 1, false),
        new("switch-case", "Caja de Switch", "Switch case", PhysicalTemplate.HingedCase, 105, 170, 11, PhysicalMedia.Cartridge, 31, 21, 3.3f, 1, true),
        new("n64-box", "Caja de cartón de N64", "N64 cardboard box", PhysicalTemplate.CardboardBox, 180, 128, 36, PhysicalMedia.Cartridge, 116, 75, 20, 1, false),
        new(CodeCardKey, "Folleto digital", "Digital booklet", PhysicalTemplate.CodeCard, 100, 150, 1.2f, PhysicalMedia.None, 0, 0, 0, 0, true),
        new(VirtualCaseKey, "Caja virtual", "Virtual case", PhysicalTemplate.VirtualCase, 135, 170, 12, PhysicalMedia.None, 0, 0, 0, 0, true)
    ];

    // Platform aliases, compared folded and without spaces or punctuation. Equivalence comes from the real format,
    // never from the name alone: PS3, PS4 and PS5 share a case only after the dimensions are checked (Verified).
    private static readonly (string Format, string[] Platforms)[] Proposals =
    [
        ("cd-jewel", ["playstation", "ps1", "psx", "psone", "playstation1", "sonyplaystation"]),
        ("dvd-case", ["playstation2", "ps2", "xbox", "xbox360", "wii", "wiiu"]),
        ("gamecube-case", ["gamecube", "nintendogamecube", "ngc", "gc"]),
        ("bluray-game", ["playstation3", "ps3", "playstation4", "ps4", "playstation5", "ps5", "xboxone", "xboxseriesx", "xboxseries"]),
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
        if (game.Source != GameSource.Rom)
            return Find(CodeCardKey)!;
        string platform = Key(game.Platform);
        var format = Proposals.FirstOrDefault(entry => entry.Platforms.Contains(platform)).Format is { } key ? Find(key)! : Find(VirtualCaseKey)!;
        if (format.Key == "cd-jewel" && DiscCount(details) > format.Capacity)
            format = Find("cd-jewel-multi")!;
        return format;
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
        var manual = Chosen(game.Id) is { } key ? Find(key) : null;
        var format = manual ?? proposed;
        int media = format.Media == PhysicalMedia.None ? 0 : Math.Clamp(DiscCount(details), 1, format.Capacity);
        return new PhysicalAssignment(format, media, manual is not null, proposed);
    }

    /// <summary>Stores the user's format for a game, or returns it to the automatic proposal with null.</summary>
    public void Choose(long gameId, string? key)
    {
        if (key is not null && Find(key) is null)
            throw new ArgumentException("Unknown physical format.", nameof(key));
        using var connection = _database.Open();
        using var command = new SqliteCommand(key is null
            ? "DELETE FROM game_physical_formats WHERE game_id=$game;"
            : "INSERT INTO game_physical_formats(game_id, format) VALUES($game, $format) ON CONFLICT(game_id) DO UPDATE SET format=excluded.format;",
            connection);
        command.Parameters.AddWithValue("$game", gameId);
        if (key is not null)
            command.Parameters.AddWithValue("$format", key);
        command.ExecuteNonQuery();
    }

    private string? Chosen(long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT format FROM game_physical_formats WHERE game_id=$game;", connection);
        command.Parameters.AddWithValue("$game", gameId);
        return command.ExecuteScalar() as string;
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
