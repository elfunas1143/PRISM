using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>
/// What the XMB brings in after three seconds on a game: the physical model of its assigned format, always the
/// digital booklet, or nothing besides the background and the music.
/// </summary>
public enum XmbRepresentation { Physical, Booklet, None }

/// <summary>The XMB look. Only the waves' colour and the background can change: the XMB has no widgets or decorations.</summary>
public sealed record XmbPreferences
{
    public string WaveColor { get; init; } = "5fc4e8";
    public string BackgroundColor { get; init; } = "0b1d2e";
    /// <summary>The user's own background image, a managed copy in <see cref="GridMedia"/>, shown under the waves.</summary>
    public string? BackgroundImage { get; init; }
    public XmbRepresentation Representation { get; init; } = XmbRepresentation.Physical;
    /// <summary>Plays the game's own music during the presentation; games without music stay silent.</summary>
    public bool Music { get; init; } = true;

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
        if (!Enum.IsDefined(Representation) || BackgroundImage is { Length: 0 or > 200 })
            throw new ArgumentException("Invalid XMB preferences.");
        return this with { WaveColor = Color(WaveColor), BackgroundColor = Color(BackgroundColor) };
    }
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
            return (JsonSerializer.Deserialize<XmbPreferences>(json) ?? XmbPreferences.Default).Validated();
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
