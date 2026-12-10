using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>
/// What the XMB brings in after three seconds on a game: the physical model of its assigned format, always the
/// digital booklet, or nothing besides the background and the music.
/// </summary>
public enum XmbRepresentation { Physical, Booklet, None }

/// <summary>
/// The XMB themes (R6-10): the PS3 colour of the month, which also dims at night; the classic blue; a dark one; or the
/// user's own wave and background colours.
/// </summary>
public enum XmbTheme { Monthly, Classic, Dark, Custom }

/// <summary>The XMB look and behaviour. The XMB has no widgets or decorations: only waves, colours and a background.</summary>
public sealed record XmbPreferences
{
    public string WaveColor { get; init; } = "5fc4e8";
    public string BackgroundColor { get; init; } = "0b1d2e";
    /// <summary>The user's own background image, a managed copy in <see cref="GridMedia"/>, shown under the waves.</summary>
    public string? BackgroundImage { get; init; }
    public XmbRepresentation Representation { get; init; } = XmbRepresentation.Physical;
    /// <summary>Plays the game's own music during the presentation; games without music stay silent.</summary>
    public bool Music { get; init; } = true;
    /// <summary>The colours in use: the monthly theme by default, as on PS3 (R6-02.2).</summary>
    public XmbTheme Theme { get; init; } = XmbTheme.Monthly;
    /// <summary>Brightness of the background, in percent (50–150).</summary>
    public int Brightness { get; init; } = 100;
    /// <summary>The XMB's navigation sounds (R6-09), besides the profile's general sound switch.</summary>
    public bool Sounds { get; init; } = true;
    /// <summary>Volume of the navigation sounds, in percent (0–100).</summary>
    public int SoundVolume { get; init; } = 80;

    public static XmbPreferences Default { get; } = new();

    public XmbPreferences Validated()
    {
        static string Color(string? value)
        {
            string color = value?.Trim().TrimStart('#').ToLowerInvariant() ?? "";
            if (color.Length != 6 || !int.TryParse(color, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out _))
                throw new ArgumentException("Invalid XMB colour.");
            return color;
        }
        if (!Enum.IsDefined(Representation) || !Enum.IsDefined(Theme) || BackgroundImage is { Length: 0 or > 200 }
            || Brightness is < 50 or > 150 || SoundVolume is < 0 or > 100)
            throw new ArgumentException("Invalid XMB preferences.");
        return this with { WaveColor = Color(WaveColor), BackgroundColor = Color(BackgroundColor) };
    }
}

/// <summary>The colours each XMB theme gives at a given moment.</summary>
public static class XmbThemes
{
    /// <summary>
    /// The base colour of each month on the original PS3 theme, January first. Approximations from captures of the
    /// console (the firmware does not document them): silver, gold, light green, pink, green, purple, turquoise, blue,
    /// violet, ochre, brown and red.
    /// </summary>
    public static IReadOnlyList<string> Months { get; } =
        ["a7adb8", "c9a227", "6cb24a", "d9729f", "2e9b49", "8c58b5", "1fa6b5", "2c6dd1", "6e4bb0", "b9822a", "86572f", "c22f2f"];

    /// <summary>The wave and background colours (RRGGBB) of the preferences' theme at <paramref name="now"/>.</summary>
    public static (string Wave, string Background) Colors(XmbPreferences preferences, DateTime now)
    {
        switch (preferences.Theme)
        {
            case XmbTheme.Classic:
                return (XmbPreferences.Default.WaveColor, XmbPreferences.Default.BackgroundColor);
            case XmbTheme.Dark:
                return ("8d939c", "08090b");
            case XmbTheme.Custom:
                return (preferences.WaveColor, preferences.BackgroundColor);
        }
        var (r, g, b) = Rgb(Months[now.Month - 1]);
        // Like the console, the background follows the time of day: full colour by day, darker at night.
        double hour = now.Hour + now.Minute / 60.0;
        double daylight = Math.Clamp(Math.Cos((hour - 13) / 24 * 2 * Math.PI) * 0.5 + 0.5, 0, 1);
        double shade = 0.34 + 0.3 * daylight;
        string background = Hex(r * shade, g * shade, b * shade);
        string wave = Hex(r + (255 - r) * 0.55, g + (255 - g) * 0.55, b + (255 - b) * 0.55);
        return (wave, background);
    }

    private static (double R, double G, double B) Rgb(string hex) =>
        (Convert.ToInt32(hex[..2], 16), Convert.ToInt32(hex[2..4], 16), Convert.ToInt32(hex[4..], 16));

    private static string Hex(double r, double g, double b) =>
        string.Concat(new[] { r, g, b }.Select(value => ((int)Math.Round(Math.Clamp(value, 0, 255))).ToString("x2", CultureInfo.InvariantCulture)));
}

public sealed class XmbStore
{
    private readonly LauncherDatabase _database;

    internal XmbStore(LauncherDatabase database) => _database = database;

    public XmbPreferences GetPreferences(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT settings FROM xmb_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteScalar() is not string json)
            return XmbPreferences.Default;
        try
        {
            var stored = (JsonSerializer.Deserialize<XmbPreferences>(json) ?? XmbPreferences.Default).Validated();
            // Before R6 there were no themes: colours chosen then stay as the user's own theme.
            using var document = JsonDocument.Parse(json);
            if (!document.RootElement.TryGetProperty(nameof(XmbPreferences.Theme), out _)
                && (stored.WaveColor != XmbPreferences.Default.WaveColor || stored.BackgroundColor != XmbPreferences.Default.BackgroundColor))
                stored = stored with { Theme = XmbTheme.Custom };
            return stored;
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return XmbPreferences.Default;
        }
    }

    /// <summary>Saves the preferences; a background image must already be a managed copy in <see cref="GridMedia"/>.</summary>
    public void SavePreferences(long profileId, XmbPreferences preferences)
    {
        preferences = preferences.Validated();
        if (preferences.BackgroundImage is { } image && _database.GridMedia.PathOf(image) is null)
            throw new ArgumentException("Unknown background image.", nameof(preferences));
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("""
            INSERT INTO xmb_preferences(profile_id, settings) VALUES($profile, $settings)
            ON CONFLICT(profile_id) DO UPDATE SET settings=excluded.settings;
            """, connection))
        {
            command.Parameters.AddWithValue("$profile", profileId);
            command.Parameters.AddWithValue("$settings", JsonSerializer.Serialize(preferences));
            command.ExecuteNonQuery();
        }
        _database.GridMedia.PruneUnused();
    }

    /// <summary>The game's own representation, or null when it follows the profile's global choice.</summary>
    public XmbRepresentation? GetException(long profileId, long gameId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand(
            "SELECT representation FROM xmb_game_representations WHERE profile_id=$profile AND game_id=$game;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        return command.ExecuteScalar() is long value && Enum.IsDefined((XmbRepresentation)value) ? (XmbRepresentation)value : null;
    }

    /// <summary>Sets an exception for one game, or removes it with null so the game follows the global choice again.</summary>
    public void SetException(long profileId, long gameId, XmbRepresentation? representation)
    {
        if (representation is { } value && !Enum.IsDefined(value))
            throw new ArgumentOutOfRangeException(nameof(representation));
        using var connection = _database.Open();
        using var command = new SqliteCommand(representation is null
            ? "DELETE FROM xmb_game_representations WHERE profile_id=$profile AND game_id=$game;"
            : """
              INSERT INTO xmb_game_representations(profile_id, game_id, representation) VALUES($profile, $game, $value)
              ON CONFLICT(profile_id, game_id) DO UPDATE SET representation=excluded.representation;
              """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$game", gameId);
        command.Parameters.AddWithValue("$value", (int)(representation ?? 0));
        command.ExecuteNonQuery();
    }

    public XmbRepresentation Effective(long profileId, long gameId) =>
        GetException(profileId, gameId) ?? GetPreferences(profileId).Representation;

    /// <summary>
    /// The XMB categories: one per platform, alphabetically, then the profile's collections, shared with the Shelf.
    /// Games come by title in every category, whatever order the Shelf uses.
    /// </summary>
    public IReadOnlyList<ShelfRow> Categories(long profileId) => _database.Shelves.Rows(profileId, ShelfPreferences.Default);
}
