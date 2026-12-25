using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum WiiColour { Blue, Green, Pink, Orange, Violet }
public enum WiiHand { Blue, Red, Green, Yellow }
/// <summary>Which channels of the menu move.</summary>
public enum WiiMotion { Always, Selected, Never }
/// <summary>Which of the game's pictures a channel shows; the ones that are missing give way to its title.</summary>
public enum WiiShow { All, CoverOver, LogoOver, Cover, Logo, Background, Icon }

/// <summary>The Wii menu's own look (its «Ajustes de la interfaz»).</summary>
public sealed record WiiPreferences
{
    public WiiColour Colour { get; init; }
    public bool Dark { get; init; }
    public bool Clock24 { get; init; }
    /// <summary>The balloon with the name of the channel under the hand.</summary>
    public bool Names { get; init; } = true;
    public WiiMotion Motion { get; init; }
    public bool Music { get; init; } = true;
    public bool Sounds { get; init; } = true;
    public WiiHand Hand { get; init; }
    /// <summary>What the squares and the presentations show, unless a game has its own.</summary>
    public WiiShow IconShows { get; init; }
    public WiiShow BannerShows { get; init; }

    public static WiiPreferences Default { get; } = new();

    public WiiPreferences Validated() => Enum.IsDefined(Colour) && Enum.IsDefined(Motion) && Enum.IsDefined(Hand) && Enum.IsDefined(IconShows) && Enum.IsDefined(BannerShows)
        ? this : throw new ArgumentException("Invalid Wii menu preferences.");
}

/// <summary>The two faces of a channel: the small square of the menu and the presentation once inside.</summary>
public enum WiiPart { Icon = 1, Banner = 2 }

/// <summary>How the logo comes in over the presentation.</summary>
public enum WiiEntrance { Fade, Zoom, Punch, Drop, Slide, Wipe, Flash, Turn, Elastic, Mist }
/// <summary>What the logo does once it is in.</summary>
public enum WiiRest { Still, Float, Beat, Shine }

/// <summary>
/// How one face of a game's channel looks: what it shows, the part of the background that is seen (its centre, from 0 to 1,
/// and how close) and the logo or the cover over it. The pictures themselves are never changed.
/// </summary>
public sealed record WiiLook
{
    public const float MaxZoom = 2.6f, MinLogo = 0.4f, MaxLogo = 1.5f, MaxDelay = 4;
    /// <summary>Null follows the settings of the interface.</summary>
    public WiiShow? Show { get; init; }
    public float X { get; init; } = 0.5f;
    public float Y { get; init; } = 0.5f;
    public float Zoom { get; init; } = 1;
    public float LogoX { get; init; } = 0.5f;
    public float LogoY { get; init; } = 0.5f;
    public float LogoSize { get; init; } = 1;
    /// <summary>Seconds from the start of the presentation until the logo comes.</summary>
    public float LogoDelay { get; init; } = 0.5f;
    public WiiEntrance Entrance { get; init; } = WiiEntrance.Zoom;
    public WiiRest Rest { get; init; } = WiiRest.Float;

    public static WiiLook Default { get; } = new();

    public WiiLook Validated()
    {
        static bool In(float value, float from, float to) => value >= from && value <= to;
        return In(X, 0, 1) && In(Y, 0, 1) && In(Zoom, 1, MaxZoom) && In(LogoX, 0, 1) && In(LogoY, 0, 1) && In(LogoSize, MinLogo, MaxLogo)
            && In(LogoDelay, 0, MaxDelay) && Enum.IsDefined(Entrance) && Enum.IsDefined(Rest) && Enum.IsDefined(Show ?? WiiShow.All)
            ? this : throw new ArgumentException("Invalid channel look.");
    }

    /// <summary>
    /// The part shown of a picture in a frame of another proportion, as fractions of the picture: the largest that fills the
    /// frame, made smaller by the zoom, and never outside the picture.
    /// </summary>
    public (float X, float Y, float Width, float Height) Crop(float picture, float frame)
    {
        float width = Math.Min(1, frame / picture) / Zoom, height = Math.Min(1, picture / frame) / Zoom;
        return (Math.Clamp(X - width / 2, 0, 1 - width), Math.Clamp(Y - height / 2, 0, 1 - height), width, height);
    }
}

public sealed record WiiNote(long Id, DateOnly Day, string Text);

/// <summary>
/// The Wii menu's data: the look of each profile, the order of its channels, its notes, and how the user left the channel
/// of each game.
/// </summary>
public sealed class WiiStore
{
    public const int MaxNote = 500;
    private readonly LauncherDatabase _database;

    internal WiiStore(LauncherDatabase database) => _database = database;

    /// <summary>Changes with every change of a channel.</summary>
    public int Version { get; private set; }

    public WiiPreferences GetPreferences(long profileId)
    {
        try
        {
            return Column(profileId, "settings") is { } json ? (JsonSerializer.Deserialize<WiiPreferences>(json) ?? WiiPreferences.Default).Validated() : WiiPreferences.Default;
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return WiiPreferences.Default;
        }
    }

    public void SavePreferences(long profileId, WiiPreferences preferences) => Save(profileId, "settings", JsonSerializer.Serialize(preferences.Validated()));

    /// <summary>The names of the channels in the order the user left them; the ones that are not in it go after.</summary>
    public IReadOnlyList<string> GetOrder(long profileId)
    {
        try
        {
            return Column(profileId, "channels") is { } json ? JsonSerializer.Deserialize<string[]>(json) ?? [] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public void SaveOrder(long profileId, IEnumerable<string> order) => Save(profileId, "channels", JsonSerializer.Serialize(order.Distinct()));

    private string? Column(long profileId, string column)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand($"SELECT {column} FROM wii_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        return command.ExecuteScalar() as string;
    }

    private void Save(long profileId, string column, string json)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand($$"""
            INSERT INTO wii_preferences(profile_id, settings, channels) VALUES($profile, '{}', '[]') ON CONFLICT DO NOTHING;
            UPDATE wii_preferences SET {{column}}=$value WHERE profile_id=$profile;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$value", json);
        command.ExecuteNonQuery();
    }

    // ---- The channel of each game ----

    /// <summary>
    /// The channels the user has changed. The columns «media» and «provider» are of the downloaded animations, which were
    /// withdrawn (instrucción del usuario, 2026-12-25): a row that has one was adjusted to it and does not count.
    /// </summary>
    public IReadOnlyDictionary<(long GameId, WiiPart Part), WiiLook> Channels()
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id, part, look FROM wii_channels WHERE media IS NULL;", connection);
        using var reader = command.ExecuteReader();
        var found = new Dictionary<(long, WiiPart), WiiLook>();
        while (reader.Read())
        {
            try
            {
                if (JsonSerializer.Deserialize<WiiLook>(reader.GetString(2)) is { } look)
                    found[(reader.GetInt64(0), (WiiPart)reader.GetInt32(1))] = look.Validated();
            }
            catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException) { }
        }
        return found;
    }

    /// <summary>Keeps how a channel looks; without a look, it goes back to the usual one.</summary>
    public void SaveChannel(long gameId, WiiPart part, WiiLook? look)
    {
        if (!Enum.IsDefined(part))
            throw new ArgumentException("Invalid channel.", nameof(part));
        string? json = look is null ? null : JsonSerializer.Serialize(look.Validated());
        using (var connection = _database.Open())
        using (var command = new SqliteCommand(json is null ? "DELETE FROM wii_channels WHERE game_id=$game AND part=$part;" : """
            INSERT INTO wii_channels(game_id, part, look) VALUES($game, $part, $look)
            ON CONFLICT(game_id, part) DO UPDATE SET media=NULL, provider='', look=excluded.look;
            """, connection))
        {
            command.Parameters.AddWithValue("$game", gameId);
            command.Parameters.AddWithValue("$part", (int)part);
            command.Parameters.AddWithValue("$look", (object?)json ?? DBNull.Value);
            command.ExecuteNonQuery();
        }
        Version++;
    }

    // ---- The board ----

    public IReadOnlyList<WiiNote> Notes(long profileId, DateOnly from, DateOnly to)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT id, day, text FROM wii_notes WHERE profile_id=$profile AND day BETWEEN $from AND $to ORDER BY id;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$from", Day(from));
        command.Parameters.AddWithValue("$to", Day(to));
        using var reader = command.ExecuteReader();
        var notes = new List<WiiNote>();
        while (reader.Read())
            notes.Add(new(reader.GetInt64(0), DateOnly.ParseExact(reader.GetString(1), "yyyy-MM-dd", CultureInfo.InvariantCulture), reader.GetString(2)));
        return notes;
    }

    public long AddNote(long profileId, DateOnly day, string text)
    {
        text = text.Trim();
        if (text.Length is 0 or > MaxNote)
            throw new ArgumentException("Invalid note.", nameof(text));
        using var connection = _database.Open();
        using var command = new SqliteCommand("INSERT INTO wii_notes(profile_id, day, text) VALUES($profile, $day, $text) RETURNING id;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$day", Day(day));
        command.Parameters.AddWithValue("$text", text);
        return (long)command.ExecuteScalar()!;
    }

    public void RemoveNote(long profileId, long id)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("DELETE FROM wii_notes WHERE id=$id AND profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$profile", profileId);
        command.ExecuteNonQuery();
    }

    private static string Day(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
