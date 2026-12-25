using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum WiiColour { Blue, Green, Pink, Orange, Violet }
public enum WiiHand { Blue, Red, Green, Yellow }
/// <summary>Which channels of the menu move.</summary>
public enum WiiMotion { Always, Selected, Never }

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

    public static WiiPreferences Default { get; } = new();

    public WiiPreferences Validated() => Enum.IsDefined(Colour) && Enum.IsDefined(Motion) && Enum.IsDefined(Hand)
        ? this : throw new ArgumentException("Invalid Wii menu preferences.");
}

/// <summary>The two animations of a channel: the small square of the menu and the presentation once inside.</summary>
public enum WiiPart { Icon = 1, Banner = 2 }

/// <summary>How the logo comes in over the presentation.</summary>
public enum WiiEntrance { Fade, Zoom, Punch, Drop, Slide, Wipe, Flash, Turn, Elastic, Mist }
/// <summary>What the logo does once it is in.</summary>
public enum WiiRest { Still, Float, Beat, Shine }

/// <summary>
/// How an animation is used: the part of the picture that is shown (its centre, from 0 to 1, and how close) and the logo
/// over it. The file itself is never changed.
/// </summary>
public sealed record WiiLook
{
    public const float MaxZoom = 2.6f, MinLogo = 0.4f, MaxLogo = 1.5f, MaxDelay = 4;
    public float X { get; init; } = 0.5f;
    public float Y { get; init; } = 0.5f;
    public float Zoom { get; init; } = 1;
    public bool Logo { get; init; }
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
            && In(LogoDelay, 0, MaxDelay) && Enum.IsDefined(Entrance) && Enum.IsDefined(Rest)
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

/// <summary>An animation chosen for a game; without a media, only its look counts and the channel is drawn by PRISM.</summary>
public sealed record WiiChannel(long GameId, WiiPart Part, string? Media, string Provider, WiiLook Look);

public sealed record WiiNote(long Id, DateOnly Day, string Text);

/// <summary>
/// The Wii menu's data: the look of each profile, the order of its channels, its notes, and the two animations of each
/// game, stored once by content in their own folder. Backups keep the reference and leave the bytes out, as with the rest.
/// </summary>
public sealed class WiiStore
{
    public const long SizeLimit = 64L * 1024 * 1024;
    public const int MaxNote = 500;
    public static readonly string[] Extensions = [".gif", ".webp", ".png", ".jpg", ".jpeg", ".webm", ".mp4"];
    private readonly LauncherDatabase _database;

    internal WiiStore(LauncherDatabase database) => _database = database;

    public string Folder => Path.Combine(Path.GetDirectoryName(_database.FilePath)!, "wii-media");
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

    // ---- The animations ----

    public WiiChannel? Channel(long gameId, WiiPart part) => Channels(gameId).GetValueOrDefault((gameId, part));

    /// <summary>The animations of every game, or of one.</summary>
    public IReadOnlyDictionary<(long GameId, WiiPart Part), WiiChannel> Channels(long? gameId = null)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT game_id, part, media, provider, look FROM wii_channels WHERE $game IS NULL OR game_id=$game;", connection);
        command.Parameters.AddWithValue("$game", (object?)gameId ?? DBNull.Value);
        using var reader = command.ExecuteReader();
        var found = new Dictionary<(long, WiiPart), WiiChannel>();
        while (reader.Read())
        {
            WiiLook look;
            try
            {
                look = (JsonSerializer.Deserialize<WiiLook>(reader.GetString(4)) ?? WiiLook.Default).Validated();
            }
            catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
            {
                look = WiiLook.Default;
            }
            var channel = new WiiChannel(reader.GetInt64(0), (WiiPart)reader.GetInt32(1), reader.IsDBNull(2) ? null : reader.GetString(2), reader.GetString(3), look);
            found[(channel.GameId, channel.Part)] = channel;
        }
        return found;
    }

    public void SaveChannel(WiiChannel channel)
    {
        if (!Enum.IsDefined(channel.Part) || channel.Media is { } media && !Managed(media))
            throw new ArgumentException("Invalid channel.", nameof(channel));
        string look = JsonSerializer.Serialize(channel.Look.Validated());
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("""
            INSERT INTO wii_channels(game_id, part, media, provider, look) VALUES($game, $part, $media, $provider, $look)
            ON CONFLICT(game_id, part) DO UPDATE SET media=excluded.media, provider=excluded.provider, look=excluded.look;
            """, connection))
        {
            command.Parameters.AddWithValue("$game", channel.GameId);
            command.Parameters.AddWithValue("$part", (int)channel.Part);
            command.Parameters.AddWithValue("$media", (object?)channel.Media ?? DBNull.Value);
            command.Parameters.AddWithValue("$provider", channel.Provider);
            command.Parameters.AddWithValue("$look", look);
            command.ExecuteNonQuery();
        }
        Version++;
        PruneUnused();
    }

    /// <summary>Back to the channel PRISM draws by itself.</summary>
    public void RemoveChannel(long gameId, WiiPart part)
    {
        using (var connection = _database.Open())
        using (var command = new SqliteCommand("DELETE FROM wii_channels WHERE game_id=$game AND part=$part;", connection))
        {
            command.Parameters.AddWithValue("$game", gameId);
            command.Parameters.AddWithValue("$part", (int)part);
            command.ExecuteNonQuery();
        }
        Version++;
        PruneUnused();
    }

    /// <summary>Copies a file of the user's into the managed folder and returns its name there.</summary>
    public string Import(string source)
    {
        var info = new FileInfo(source.Trim().Trim('"'));
        if (!info.Exists)
            throw new FileNotFoundException("The animation was not found.", source);
        if (info.Length is 0 or > SizeLimit)
            throw new InvalidDataException("Unsupported animation size.");
        return Import(File.ReadAllBytes(info.FullName));
    }

    /// <summary>Stores an animation by what it is, whatever its name said, and returns its managed name.</summary>
    public string Import(byte[] bytes)
    {
        if (bytes.Length is 0 or > (int)SizeLimit || Extension(bytes) is not { } extension)
            throw new InvalidDataException("Unsupported animation.");
        string name = Convert.ToHexStringLower(SHA256.HashData(bytes)) + extension, target = Path.Combine(Folder, name);
        Directory.CreateDirectory(Folder);
        if (File.Exists(target))
        {
            // Just chosen: the next clean-up leaves it alone.
            File.SetLastWriteTimeUtc(target, DateTime.UtcNow);
            return name;
        }
        string staged = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(staged, bytes);
            File.Move(staged, target, overwrite: true);
        }
        finally
        {
            File.Delete(staged);
        }
        return name;
    }

    /// <summary>The kind of an animation from its first bytes, or null when the channels cannot show it.</summary>
    public static string? Extension(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 12 && bytes[..4].SequenceEqual(new byte[] { 0x1A, 0x45, 0xDF, 0xA3 }) ? ".webm"
        : bytes.Length >= 12 && bytes[4..8].SequenceEqual("ftyp"u8) ? ".mp4"
        : ArtworkProviders.ImageExtension(bytes);

    private static bool Managed(string name) => name.Length is > 64 and < 72 && name[..64].All(char.IsAsciiHexDigitLower) && Extensions.Contains(name[64..]);

    public string? PathOf(string? name) => name is not null && Managed(name) && Path.Combine(Folder, name) is var path && File.Exists(path) ? path : null;

    /// <summary>
    /// Deletes the animations no channel uses any more. One stored in the last hour stays: it may be on its way to a channel.
    /// </summary>
    public int PruneUnused()
    {
        if (!Directory.Exists(Folder))
            return 0;
        var used = Channels().Values.Select(channel => channel.Media).OfType<string>().ToHashSet(StringComparer.OrdinalIgnoreCase);
        int removed = 0;
        foreach (string file in Directory.EnumerateFiles(Folder).Where(file => Managed(Path.GetFileName(file)) && !used.Contains(Path.GetFileName(file))))
        {
            try
            {
                if (DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < TimeSpan.FromHours(1))
                    continue;
                File.Delete(file);
                removed++;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
        }
        return removed;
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
