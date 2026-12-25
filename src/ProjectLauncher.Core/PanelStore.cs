using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace ProjectLauncher.Core;

/// <summary>The panel's colours: the original green, and the same drawing turned to another hue.</summary>
public enum PanelTone { Green, Amber, Blue, Magenta }

/// <summary>What the orb of the main menu carries: the crossed X of the original panel, or PRISM's own prism.</summary>
public enum PanelEmblem { Cross, Prism }

/// <summary>The panel's own look (its «Personalizar» screen).</summary>
public sealed record PanelPreferences
{
    public PanelTone Tone { get; init; } = PanelTone.Green;
    public PanelEmblem Emblem { get; init; } = PanelEmblem.Cross;
    /// <summary>The wire mesh of the background drifts; reduced motion stops it whatever this says.</summary>
    public bool MovingMesh { get; init; } = true;
    /// <summary>The panel's sounds, with their own switch whatever the general one of the confirmations says.</summary>
    public bool Sounds { get; init; } = true;
    /// <summary>With the sounds, the original's ambience: a background and what breaks in now and then.</summary>
    public bool Ambience { get; init; } = true;

    public static PanelPreferences Default { get; } = new();

    public PanelPreferences Validated() => Enum.IsDefined(Tone) && Enum.IsDefined(Emblem) ? this : throw new ArgumentException("Invalid panel preferences.");
}

public sealed class PanelStore
{
    private readonly LauncherDatabase _database;

    internal PanelStore(LauncherDatabase database) => _database = database;

    public PanelPreferences GetPreferences(long profileId)
    {
        using var connection = _database.Open();
        using var command = new SqliteCommand("SELECT settings FROM panel_preferences WHERE profile_id=$profile;", connection);
        command.Parameters.AddWithValue("$profile", profileId);
        if (command.ExecuteScalar() is not string json)
            return PanelPreferences.Default;
        try
        {
            return (JsonSerializer.Deserialize<PanelPreferences>(json) ?? PanelPreferences.Default).Validated();
        }
        catch (Exception error) when (error is JsonException or ArgumentException or NotSupportedException)
        {
            return PanelPreferences.Default;
        }
    }

    public void SavePreferences(long profileId, PanelPreferences preferences)
    {
        string json = JsonSerializer.Serialize(preferences.Validated());
        using var connection = _database.Open();
        using var command = new SqliteCommand("""
            INSERT INTO panel_preferences(profile_id, settings) VALUES($profile, $settings)
            ON CONFLICT(profile_id) DO UPDATE SET settings=excluded.settings;
            """, connection);
        command.Parameters.AddWithValue("$profile", profileId);
        command.Parameters.AddWithValue("$settings", json);
        command.ExecuteNonQuery();
    }
}
