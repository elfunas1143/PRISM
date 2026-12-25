using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

public enum SpiralColour { Blue, Pink, Green, Violet, Orange, Night }
/// <summary>What is drawn over the colour of the background.</summary>
public enum SpiralBackdrop { Waves, Spiral, Plain }
/// <summary>What the screen of the memory card shows, in every window, as chosen in Archivo.</summary>
public enum SpiralCardMode { Clock, Game, Pet, Minigame, Music }
public enum SpiralCorner { Right, Left, Hidden }
public enum SpiralCardColour { White, Blue, Green, Red, Yellow }

/// <summary>The look of «Espiral» (its settings) and what the user left in the memory card (its Archivo).</summary>
public sealed record SpiralPreferences
{
    public SpiralColour Colour { get; init; }
    public SpiralBackdrop Backdrop { get; init; }
    public bool Motion { get; init; } = true;
    /// <summary>The icons turn and rise while they are chosen.</summary>
    public bool Swing { get; init; } = true;
    public SpiralCorner Corner { get; init; }
    public SpiralCardColour Card { get; init; }
    public bool Clock24 { get; init; } = true;
    public bool Sounds { get; init; } = true;
    public bool Boot { get; init; } = true;

    public SpiralCardMode Mode { get; init; }
    /// <summary>The game of the card; 0 is the last one played.</summary>
    public long Game { get; init; }
    /// <summary>The best score of the minigame.</summary>
    public int Record { get; init; }

    public static SpiralPreferences Default { get; } = new();

    /// <summary>The usual look, with what is in the card as it was.</summary>
    public SpiralPreferences Reset() => Default with { Mode = Mode, Game = Game, Record = Record };

    public SpiralPreferences Validated() => Enum.IsDefined(Colour) && Enum.IsDefined(Backdrop) && Enum.IsDefined(Corner) && Enum.IsDefined(Card) && Enum.IsDefined(Mode) && Game >= 0 && Record >= 0
        ? this : throw new ArgumentException("Invalid Espiral preferences.");
}

public sealed class SpiralStore
{
    private readonly LauncherDatabase _database;

    internal SpiralStore(LauncherDatabase database) => _database = database;

    public SpiralPreferences GetPreferences(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT settings FROM spiral_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        try
        {
            return command.ExecuteScalar() is string json ? (JsonSerializer.Deserialize<SpiralPreferences>(json) ?? SpiralPreferences.Default).Validated() : SpiralPreferences.Default;
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return SpiralPreferences.Default;
        }
    }

    public void SavePreferences(long profileId, SpiralPreferences preferences)
    {
        string json = JsonSerializer.Serialize(preferences.Validated());
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO spiral_preferences(profile_id, settings) VALUES($profile, $settings)
            ON CONFLICT(profile_id) DO UPDATE SET settings=excluded.settings;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$settings", json);
        command.ExecuteNonQuery();
    }
}
